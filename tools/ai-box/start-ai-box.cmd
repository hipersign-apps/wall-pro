@echo off
rem Hipersign AI computer: runs the vision model for Wall Pro controllers on TCP 8090.
rem Set KEY to a long secret, and give the same key in Wall Pro (Control room AI > Vision > Set up).
set KEY=change-this-to-a-long-secret
set MODEL=C:\HipersignAI\models\Qwen2.5-VL-7B-Instruct-Q4_K_M.gguf
set PROJ=C:\HipersignAI\models\mmproj-Qwen2.5-VL-7B-Instruct-Q8_0.gguf
netsh advfirewall firewall show rule name="Hipersign AI computer" >nul 2>&1 || netsh advfirewall firewall add rule name="Hipersign AI computer" dir=in action=allow protocol=TCP localport=8090
cd /d C:\HipersignAI\runtime
llama-server.exe -m "%MODEL%" --mmproj "%PROJ%" --host 0.0.0.0 --port 8090 --api-key %KEY% -ngl 999 -c 16384 -np 2 --jinja --no-webui
