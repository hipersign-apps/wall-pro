#!/bin/sh
# Hipersign AI computer: runs the vision model for Wall Pro controllers on TCP 8090.
# Set KEY to a long secret, and give the same key in Wall Pro (Control room AI > Vision > Set up).
KEY=change-this-to-a-long-secret
MODEL=/opt/hipersign-ai/models/Qwen2.5-VL-7B-Instruct-Q4_K_M.gguf
PROJ=/opt/hipersign-ai/models/mmproj-Qwen2.5-VL-7B-Instruct-Q8_0.gguf
cd /opt/hipersign-ai/runtime && exec ./llama-server -m "$MODEL" --mmproj "$PROJ" --host 0.0.0.0 --port 8090 --api-key "$KEY" -ngl 999 -c 16384 -np 2 --jinja --no-webui
