# Hipersign AI computer (vision AI, phase 2)

A separate PC that runs the vision model for one or more Wall Pro controllers, so the controller's own graphics keep
driving the wall. Recommended for more than 30 cameras, or when the controller's card already drives a large wall.

## What it needs

- NVIDIA RTX 4060 Ti 16 GB or better (RTX 4070 Ti Super 16 GB, RTX A4000 16 GB), with NVIDIA's own driver
- 8-core processor, 32 GB of memory, 1 TB NVMe disk, gigabit Ethernet on the controllers' network
- Windows 10/11 64-bit or Ubuntu 22.04/24.04

About 30 camera looks a minute per card with the 7B model, or about 60 with the 3B model.

## Setting it up (Windows)

1. Make a folder `C:\HipersignAI`.
2. Copy into `C:\HipersignAI\runtime` the `runtime` folder of the Hipersign AI pack (the same `.wpa` the
   controllers use; it is a zip file: open it and take the runtime folder). It holds `llama-server.exe`.
3. Download the two model files into `C:\HipersignAI\models`:
   - https://huggingface.co/ggml-org/Qwen2.5-VL-7B-Instruct-GGUF/resolve/main/Qwen2.5-VL-7B-Instruct-Q4_K_M.gguf
   - https://huggingface.co/ggml-org/Qwen2.5-VL-7B-Instruct-GGUF/resolve/main/mmproj-Qwen2.5-VL-7B-Instruct-Q8_0.gguf

   (For a smaller card, the 3B files from ggml-org/Qwen2.5-VL-3B-Instruct-GGUF; set MODEL and PROJ in the script.)
4. Copy `start-ai-box.cmd` there, open it in Notepad and set `KEY` to a long secret of your own.
5. Run it as administrator once (it opens TCP 8090 in Windows Firewall), then make it start with Windows
   (Task Scheduler: "At startup", run whether signed in or not).
6. On each controller: Video Wall → Control room AI → Vision → Set up → "A separate Hipersign AI computer",
   address `http://<this PC's IP>:8090`, the same key.

## Setting it up (Ubuntu)

Same files under `/opt/hipersign-ai` (the runtime for Linux, or `llama-server` built from llama.cpp with CUDA),
then `start-ai-box.sh` (set KEY first); run it as a systemd service.

The models are Apache 2.0 (Qwen2.5-VL); llama.cpp is MIT. Nothing leaves your network: the controllers send camera
pictures to this PC only.
