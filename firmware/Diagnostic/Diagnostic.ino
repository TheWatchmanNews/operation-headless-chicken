#include <Wire.h>
uint8_t address;
uint32_t good, errors;
bool readRegisters(uint8_t reg, uint8_t* data, size_t count) {
  Wire.beginTransmission(address);
  Wire.write(reg);
  if (Wire.endTransmission(false) || Wire.requestFrom(address, count) != count) return false;
  for (size_t i=0; i<count; ++i) data[i]=Wire.read();
  return true;
}
bool writeRegister(uint8_t reg, uint8_t value) {
  Wire.beginTransmission(address);
  Wire.write(reg); Wire.write(value);
  return Wire.endTransmission()==0;
}
bool ready;
void setup() {
  Serial.begin(115200);
  Wire.begin(8,9,400000); Wire.setTimeOut(10);
  delay(2000);
  for (int i=1; i<127; ++i) {
    Wire.beginTransmission(i);
    if (Wire.endTransmission()==0) {
      Serial.printf("ACK 0x%02X\n",i);
      if (i==0x68 || i==0x69) address=i;
    }
  }
  uint8_t id=0;
  ready=address && readRegisters(0x75,&id,1) && id==0x68 &&
        writeRegister(0x6b,1) && writeRegister(0x1a,3) &&
        writeRegister(0x19,9) && writeRegister(0x1b,0) && writeRegister(0x1c,0);
  Serial.printf("address=%02X WHO_AM_I=%02X ready=%d\n",address,id,ready);
}
void loop() {
  uint8_t bytes[14];
  if (!ready || !readRegisters(0x3b,bytes,14)) {
    if (++errors%100==1) Serial.printf("sensor failure count=%lu\n",(unsigned long)errors);
  } else {
    int16_t v[7];
    for(int i=0;i<7;i++) v[i]=int16_t((uint16_t(bytes[2*i])<<8)|bytes[2*i+1]);
    if (++good%50==0) Serial.printf("addr=%02X id=68 samples=%lu errors=%lu a_g=%.4f %.4f %.4f gyro_dps=%.3f %.3f %.3f temp_C=%.2f\n",
      address,(unsigned long)good,(unsigned long)errors,v[0]/16384.,v[1]/16384.,v[2]/16384.,
      v[4]/131.,v[5]/131.,v[6]/131.,v[3]/340.+36.53);
  }
  delay(10);
}
