"""Offline fusion of a 100 Hz inertial orientation and a slower visual pose."""
from collections import deque
from math import exp, isfinite, dist

def wrap(x):
    return (x+180.)%360.-180.

def clamp(x,limit):
    return max(-limit,min(limit,x))

class Fusion:
    def __init__(self, latency=.12, yaw_sign=1):
        self.latency=latency
        self.yaw_sign=yaw_sign
        self.history=deque()
        self.reference=None
        self.offset=0.
        self.position=[0.,0.,0.]
        self.neutral=None
        self.target=None
        self.candidate=None
        self.last_good=None
        self.streak=0
        self.last_tick=None
        self.visual_valid=False
        self.last_correction=0.
        self.steady_since=None
        self.filtered_yaw=None

    def imu(self,t,rotation):
        if self.history and t-self.history[-1][0]>.25:
            self.history.clear()
            self.lost()
        self.history.append((t,rotation))
        while self.history and t-self.history[0][0]>.8:self.history.popleft()
        if self.last_good is None or t-self.last_good>.20:self.lost()
        dt=min(.035,max(0,t-self.last_tick)) if self.last_tick is not None else 0
        self.last_tick=t
        if self.visual_valid and self.target is not None:
            for i in range(3):
                error=self.target[i]-self.position[i]
                self.position[i]+=clamp(error*(1-exp(-dt/.09)),55*dt)
        return (*self.position,wrap(rotation[0]+self.offset),rotation[1],rotation[2])

    def lost(self):
        self.visual_valid=False
        self.target=None
        self.streak=0
        self.steady_since=None
        self.filtered_yaw=None

    def visual(self,t,pose):
        if len(pose)!=6 or not all(isfinite(v) for v in pose) or max(map(abs,pose[:3]))>150:
            self.lost();return
        if not self.history or t-self.history[-1][0]>.10:
            self.lost();return
        prev=self.candidate
        self.candidate=(t,pose)
        if prev is None or t-prev[0]>.20:
            self.lost();return
        dt=t-prev[0]
        if dt<.001:return
        if dist(pose[:3],prev[1][:3])>max(4.,110*dt) or abs(wrap(pose[3]-prev[1][3]))>max(8.,180*dt):
            self.lost();return
        self.last_good=t
        self.streak+=min(dt,.08)
        if self.streak<.48:return
        self.visual_valid=True
        if self.neutral is None:self.neutral=pose[:3]
        self.target=[p-n for p,n in zip(pose[:3],self.neutral)]
        target_time=t-self.latency
        hist=list(self.history)
        if target_time<hist[0][0] or target_time>hist[-1][0]:return
        for (a,ar),(b,br) in zip(hist,hist[1:]):
            if a<=target_time<=b and b>a:
                historical=ar[0]+wrap(br[0]-ar[0])*(target_time-a)/(b-a)
                break
        else:return
        # Block corrections during and after turns, including uncertain camera delay.
        recent=[r for when,r in hist if when>=t-max(.32,self.latency+.16)]
        moving=any(abs(wrap(r[i]-recent[0][i]))>2. for r in recent for i in range(3))
        visual=self.yaw_sign*pose[3]
        if moving or abs(pose[4])>38 or abs(pose[5])>38:
            self.filtered_yaw=None
            self.steady_since=None;return
        if self.filtered_yaw is None:self.filtered_yaw=visual
        residual=wrap(visual-self.filtered_yaw)
        if abs(residual)>14:
            self.filtered_yaw=visual
            self.steady_since=None;return
        self.filtered_yaw=wrap(self.filtered_yaw+residual*(1-exp(-dt/.55)))
        if self.steady_since is None:self.steady_since=t;return
        if t-self.steady_since<.35:return
        visual=self.filtered_yaw
        if self.reference is None:self.reference=wrap(historical+self.offset-visual)
        error=wrap(visual+self.reference-historical-self.offset)
        if abs(error)>35:return
        self.offset=wrap(self.offset+clamp(error*(1-exp(-dt/7.)),.8*dt))
        self.last_correction=t
