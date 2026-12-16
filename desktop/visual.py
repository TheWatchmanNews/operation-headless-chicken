"""Read the named DirectShow camera. Emit pose, acquisition time and reliability on localhost."""
import argparse,json,math,socket,struct,subprocess,sys,time
from pathlib import Path
ROOT=Path(__file__).resolve().parent
import numpy as np
import cv2 as cv
cv.setNumThreads(1)
WIRE=struct.Struct("<8d")  # pose, acquisition monotonic seconds, confidence
def run(settings, seconds=0, cue_file=None, stop_file=None):
    cfg=json.loads(Path(settings).read_text(encoding="utf-8"))
    models=Path(cfg["models"])
    local=cv.dnn.readNetFromONNX(str(models/"head-localizer.onnx"))
    head=cv.dnn.readNetFromONNX(str(models/"head-pose-0.4-small-f32.onnx"))
    w,h=640,480
    preview=None
    if cue_file:
        import tkinter as tk
        preview=tk.Tk()
        preview.title("Headless Chicken - live mirror and movement cues")
        cue_label=tk.Label(preview,font=("Segoe UI",17,"bold"),wraplength=620)
        cue_label.pack()
        picture=tk.Label(preview)
        picture.pack()
        status=tk.Label(preview,font=("Segoe UI",13))
        status.pack()
    cascade_path=Path(cv.__file__).parent/"data"/"haarcascade_frontalface_default.xml"
    detector=cv.CascadeClassifier(str(cascade_path)) if cascade_path.exists() else None
    face_hint=None
    focal=w/(2*math.tan(math.radians(cfg.get("horizontal_fov",65))/2))
    args=[cfg["ffmpeg"],"-hide_banner","-loglevel","error","-nostdin","-f","dshow","-video_size","640x480","-framerate","30","-i","video="+cfg["camera"],"-an","-vf","fps=15","-pix_fmt","gray","-f","rawvideo","pipe:1"]
    with subprocess.Popen(args,stdout=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW) as cam, socket.socket(socket.AF_INET,socket.SOCK_DGRAM) as udp:
        start=time.monotonic();n=good=0;stats=[]
        try:
            while not seconds or time.monotonic()-start<seconds:
                if stop_file and Path(stop_file).exists():break
                data=cam.stdout.read(w*h)
                if len(data)!=w*h:raise RuntimeError("Camera stopped delivering frames")
                t=time.monotonic()
                frame=np.frombuffer(data,np.uint8).reshape(h,w)
                # Give small or dim faces a second pass at a larger image scale.
                score=-1.
                regions=[(0,0,w,h),(w//6,h//6,2*w//3,2*h//3)]
                if detector is not None and not detector.empty() and n%4==0:
                    half=cv.resize(frame,(w//2,h//2),interpolation=cv.INTER_AREA)
                    faces=detector.detectMultiScale(cv.equalizeHist(half),1.1,6,minSize=(18,18))
                    if len(faces)==1:
                        fx,fy,fw,fh=map(int,faces[0])
                        face_hint=(2*fx+fw,2*fy+fh,2*fw)
                    else:face_hint=None
                if face_hint:
                    hx,hy,hw=face_hint
                    rw=max(160,min(w,int(hw*3.2)));rh=min(h,int(rw*.78))
                    regions.insert(0,(max(0,min(w-rw,int(hx-rw/2))),max(0,min(h-rh,int(hy-rh/2))),rw,rh))
                # Rotate one magnified search region through the frame for reacquisition.
                rw,rh=w//2,h//2
                regions.append((((n//2)%3)*(w-rw)//2,((n//6)%3)*(h-rh)//2,rw,rh))
                for left,top,width,height in regions:
                    view=frame[top:top+height,left:left+width]
                    small=cv.resize(view,(288,224),interpolation=cv.INTER_AREA)
                    if width<w:
                        lo,hi=np.percentile(small,(3,97))
                        small=np.clip((small.astype(np.float32)-lo)*210/max(45,hi-lo)+15,0,255)
                    local.setInput((small.astype(np.float32)/255.-.5)[None,None])
                    box=local.forward().ravel()
                    prob=1/(1+math.exp(-float(np.clip(box[0],-40,40))))
                    if prob>score:
                        score=prob
                        x1,y1,x2,y2=(box[1:]+1)*np.array([width,height,width,height])*.5+np.array([left,top,left,top])
                    if score>.85:break
                pose=(0.,)*6
                if score>.85:
                    edge=int(max(x2-x1,y2-y1));cx=(x1+x2)*.5;cy=(y1+y2)*.5
                    if 32<=edge<=h and 0<=cx<w and 0<=cy<h:
                        patch=cv.getRectSubPix(frame,(edge,edge),(float(cx),float(cy)))
                        patch=cv.resize(patch,(129,129),interpolation=cv.INTER_AREA)
                        bright=float(np.percentile(patch,90))
                        head.setInput((patch.astype(np.float32)*(.45/max(5,bright) if bright<127 else 1/255)-.5)[None,None])
                        pos,quat,_,_,uncert=head.forward(head.getUnconnectedOutLayersNames())
                        dx,dy,r=pos.ravel()*edge*.5
                        x,y,z,qw=quat.ravel()
                        if r>8 and np.isfinite(uncert).all() and np.max(np.abs(uncert))<.4:
                            depth=cfg.get("head_radius_cm",10)*focal/r
                            yaw=math.degrees(math.atan2(2*(qw*y+x*z),1-2*(x*x+y*y)))
                            pitch=math.degrees(math.asin(max(-1,min(1,2*(qw*x-y*z)))))
                            roll=math.degrees(math.atan2(2*(qw*z+x*y),1-2*(x*x+z*z)))
                            pose=((cx+dx-w/2)*depth/focal,(h/2-cy-dy)*depth/focal,-depth,yaw,pitch,roll)
                            good+=1
                        else:score=0
                    else:score=0
                udp.sendto(WIRE.pack(*pose,t,score),("127.0.0.1",cfg["visual_port"]))
                if preview is not None:
                    mirror=cv.cvtColor(cv.flip(frame,1),cv.COLOR_GRAY2RGB)
                    locked=score>.85 and pose[2]!=0
                    if locked:
                        cv.rectangle(mirror,(w-int(x2),int(y1)),(w-int(x1),int(y2)),(50,225,115),3)
                    try:cue=Path(cue_file).read_text(encoding="utf-8").strip()
                    except OSError:cue=""
                    if cue=="__FINISHED__":break
                    cue_label.configure(text=cue or "Face the camera and sit normally")
                    status.configure(text="Face tracked" if locked else "Searching - keep your whole face in the mirror")
                    photo=tk.PhotoImage(data=b"P6\n640 480\n255\n"+mirror.tobytes(),format="PPM")
                    picture.configure(image=photo);picture.image=photo
                    preview.update()
                n+=1
                if seconds and n%15==0 and score>0:print("frame",n,"score",round(score,3),"center%",(int((x1+x2)*50/w),int((y1+y2)*50/h)),"boxw%",int((x2-x1)*100/w),"pose",tuple(round(v,1) for v in pose),flush=True)
        finally:
            cam.terminate();cam.wait(timeout=4)
            print("camera frames",n,"accepted",good,"elapsed",round(time.monotonic()-start,3),flush=True)
if __name__=="__main__":
    a=argparse.ArgumentParser();a.add_argument("--settings",required=True);a.add_argument("--seconds",type=float,default=0);a.add_argument("--cue-file");a.add_argument("--stop-file");args=a.parse_args();run(args.settings,args.seconds,args.cue_file,args.stop_file)
