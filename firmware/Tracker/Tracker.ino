#include "Types.h"
#include <Wire.h>
#include <WiFi.h>
#include <WiFiUdp.h>
#include <Preferences.h>
#include <esp_wifi.h>

// Right-handed body frame. Set these to a signed permutation with determinant +1.
constexpr int mountAxes[]={1,2,3};


Quat q={1,0,0,0}, origin=q;
Quat product(Quat a,Quat b){
  return {a.w*b.w-a.x*b.x-a.y*b.y-a.z*b.z,a.w*b.x+a.x*b.w+a.y*b.z-a.z*b.y,
    a.w*b.y-a.x*b.z+a.y*b.w+a.z*b.x,a.w*b.z+a.x*b.y-a.y*b.x+a.z*b.w};
}
float length3(Vec a){return sqrtf(a.x*a.x+a.y*a.y+a.z*a.z);}
Vec frame(float x,float y,float z){
  float v[]={x,y,z},out[3];
  for(int i=0;i<3;i++){int k=mountAxes[i];out[i]=(k<0?-1:1)*v[abs(k)-1];}
  return {out[0],out[1],out[2]};
}
uint8_t addr=0x68;
bool readReg(uint8_t reg,uint8_t *p,size_t n){
  Wire.beginTransmission(addr); Wire.write(reg);
  if(Wire.endTransmission(false)||Wire.requestFrom(addr,n)!=n)return false;
  for(size_t i=0;i<n;i++)p[i]=Wire.read();
  return true;
}
bool writeReg(uint8_t r,uint8_t v){
  Wire.beginTransmission(addr);Wire.write(r);Wire.write(v);
  return Wire.endTransmission()==0;
}
bool sensorInit(){
  for(uint8_t i=0x68;i<=0x69;i++){addr=i; uint8_t id;
    if(readReg(0x75,&id,1)&&id==0x68)return writeReg(0x6b,1)&&writeReg(0x1a,3)&&writeReg(0x19,9)&&writeReg(0x1b,8)&&writeReg(0x1c,0);
  }return false;
}
struct Config {char ssid[33],key[65],host[16];uint16_t port;};
Config cfg={}; Preferences prefs; WiFiUDP udp; IPAddress dest;
bool wired=false, ready=false, haveSensor=false;
uint32_t errors=0, samples=0, sent=0, nextTick=0, prev=0, retryAt=0, netRetry=0;
Vec bias={}, mean={}, startAccel={}, accelSum={}; float gyroVariance=0; unsigned count=0;
void calibrate(){ready=false;count=0;Serial.println("CALIBRATING: hold still for 4 seconds");}
bool localHost(IPAddress ip){
  return ip[0]==10||(ip[0]==192&&ip[1]==168)||(ip[0]==172&&ip[1]>=16&&ip[1]<=31);
}
void connectWifi(){
  if(!cfg.ssid[0]||!dest.fromString(cfg.host)||!localHost(dest))return;
  WiFi.persistent(false);WiFi.mode(WIFI_STA);WiFi.setSleep(false);
  WiFi.setAutoReconnect(true);WiFi.begin(cfg.ssid,cfg.key);netRetry=millis();
}
void command(char *line){
  if(!strcmp(line,"USB")){wired=true; WiFi.mode(WIFI_OFF);Serial.println("USB OK");return;}
  if(!strcmp(line,"WIFI")){wired=false;connectWifi();return;}
  if(!strcmp(line,"CAL")){calibrate();return;}
  if(!strcmp(line,"STATUS")){
    Serial.printf("ready=%d cal=%u n=%lu errors=%lu udp=%lu wifi=%d ip=%s bias=%.4f,%.4f,%.4f\n",ready,count,
      (unsigned long)samples,(unsigned long)errors,(unsigned long)sent,WiFi.status(),WiFi.localIP().toString().c_str(),bias.x,bias.y,bias.z);return;
  }
  // Serial-only configuration. Fields use tabs; SSID and passphrase never echoed.
  if(!strncmp(line,"SET\t",4)){
    char *state=nullptr,*s=strtok_r(line+4,"\t",&state),*k=strtok_r(nullptr,"\t",&state),
         *h=strtok_r(nullptr,"\t",&state),*p=strtok_r(nullptr,"\t",&state);
    IPAddress ip; long port=p?atol(p):0;
    if(!s||!k||!h||strlen(s)>32||strlen(k)>64||strlen(k)<8||!ip.fromString(h)||!localHost(ip)||port<1||port>65535){
      Serial.println("SET INVALID");return;
    }
    Config copy={};strlcpy(copy.ssid,s,sizeof(copy.ssid));strlcpy(copy.key,k,sizeof(copy.key));
    strlcpy(copy.host,h,sizeof(copy.host));copy.port=port;
    if(prefs.putBytes("config",&copy,sizeof(copy))!=sizeof(copy)){Serial.println("SAVE FAILED");return;}
    cfg=copy;wired=false;connectWifi();Serial.println("SET OK");
  }
}
void commands(){
  static char buf[180];static unsigned used=0;static bool overflow=false;
  while(Serial.available()){
    char c=Serial.read();
    if(c=='\n'){buf[used]=0;if(!overflow)command(buf);memset(buf,0,sizeof(buf));used=0;overflow=false;}
    else if(c!='\r'){if(used<sizeof(buf)-1)buf[used++]=c;else overflow=true;}
  }
}
void startup(Vec a,Vec g){
  if(count==0){startAccel=a;mean={};accelSum={};gyroVariance=0;}
  Vec movement={a.x-startAccel.x,a.y-startAccel.y,a.z-startAccel.z};
  if(fabsf(length3(a)-1)>.12f||length3(g)>12||length3(movement)>.045f){count=0;return;}
  Vec delta={g.x-mean.x,g.y-mean.y,g.z-mean.z};
  mean.x+=delta.x/(count+1);mean.y+=delta.y/(count+1);mean.z+=delta.z/(count+1);
  gyroVariance+=delta.x*(g.x-mean.x)+delta.y*(g.y-mean.y)+delta.z*(g.z-mean.z);
  accelSum.x+=a.x;accelSum.y+=a.y;accelSum.z+=a.z;
  if(++count<400)return;
  if(gyroVariance/count>.25f){count=0;return;}
  bias=mean;
  float r=atan2f(accelSum.y,accelSum.z)*.5f;
  float p=atan2f(-accelSum.x,hypotf(accelSum.y,accelSum.z))*.5f;
  q={cosf(r)*cosf(p),sinf(r)*cosf(p),cosf(r)*sinf(p),-sinf(r)*sinf(p)};
  origin={q.w,-q.x,-q.y,-q.z};ready=true;Serial.println("READY");
}
void update(Vec a,Vec g,float dt){
  g={(g.x-bias.x)*DEG_TO_RAD,(g.y-bias.y)*DEG_TO_RAD,(g.z-bias.z)*DEG_TO_RAD};
  float n=length3(a);
  if(fabsf(n-1)<.12f){
    Vec grav={2*(q.x*q.z-q.w*q.y),2*(q.y*q.z+q.w*q.x),1-2*(q.x*q.x+q.y*q.y)};
    const float gain=1.4f/n;
    g.x+=gain*(a.y*grav.z-a.z*grav.y);g.y+=gain*(a.z*grav.x-a.x*grav.z);g.z+=gain*(a.x*grav.y-a.y*grav.x);
  }
  Quat d=product(q,{0,g.x,g.y,g.z});float k=.5f*dt;
  q={q.w+k*d.w,q.x+k*d.x,q.y+k*d.y,q.z+k*d.z};
  n=sqrtf(q.w*q.w+q.x*q.x+q.y*q.y+q.z*q.z);q={q.w/n,q.x/n,q.y/n,q.z/n};
  Quat v=product(q,origin);
  double pose[]={0,0,0,atan2f(2*(v.w*v.z+v.x*v.y),1-2*(v.y*v.y+v.z*v.z))*RAD_TO_DEG,
    asinf(constrain(2*(v.w*v.y-v.z*v.x),-1.f,1.f))*RAD_TO_DEG,atan2f(2*(v.w*v.x+v.y*v.z),1-2*(v.x*v.x+v.y*v.y))*RAD_TO_DEG};
  static_assert(sizeof(pose)==48,"OpenTrack packet length");
  if(wired){if(Serial.availableForWrite()>63)Serial.printf("P,%.4f,%.4f,%.4f\n",pose[3],pose[4],pose[5]);}
  else if(cfg.port&&WiFi.status()==WL_CONNECTED&&udp.beginPacket(dest,cfg.port)){
    size_t written=udp.write((uint8_t*)pose,sizeof(pose));if(udp.endPacket()&&written==sizeof(pose))sent++;
  }
}
void setup(){
  Serial.begin(115200);Wire.begin(8,9,400000);Wire.setTimeOut(8);
  prefs.begin("headchicken",false);
  if(prefs.getBytesLength("config")==sizeof(cfg))prefs.getBytes("config",&cfg,sizeof(cfg));
  connectWifi();calibrate();
}
void loop(){
  commands();
  if(!wired&&cfg.port&&WiFi.status()!=WL_CONNECTED&&millis()-netRetry>15000){connectWifi();}
  if(!haveSensor){
    if((int32_t)(millis()-retryAt)<0){delay(1);return;}
    haveSensor=sensorInit();retryAt=millis()+500;if(!haveSensor)return;
    calibrate();prev=0;nextTick=micros()+10000;
  }
  uint32_t now=micros();if((int32_t)(now-nextTick)<0){delay(1);return;}
  nextTick+=10000;if((int32_t)(now-nextTick)>=0)nextTick=now+10000;
  uint32_t elapsed=now-prev;prev=now;
  uint8_t b[14]; if(!readReg(0x3b,b,14)){errors++;haveSensor=false;ready=false;return;}
  int16_t v[7];for(int i=0;i<7;i++)v[i]=int16_t((uint16_t(b[i*2])<<8)|b[i*2+1]);
  Vec a=frame(v[0]/16384.f,v[1]/16384.f,v[2]/16384.f);
  Vec g=frame(v[4]/65.5f,v[5]/65.5f,v[6]/65.5f);samples++;
  if(elapsed>50000){calibrate();return;}
  if(!ready)startup(a,g);else update(a,g,elapsed*.000001f);
}
