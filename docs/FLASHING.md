# Flashing the device

**Not tested on hardware.** The target is an M5Stack Atom VoiceS3R. The firmware image is expected to be `ESP32_S3_OCTAL`, to be confirmed at the first flash.

```powershell
dotnet tool restore
dotnet nanoff --target ESP32_S3_OCTAL --serialport COM5 --update
```

Then deploy `Shutters.Box` from Visual Studio, with the device selected in the Device Explorer.
