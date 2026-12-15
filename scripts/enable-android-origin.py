#!/usr/bin/env python3
"""Add Capacitor's HTTPS origin without replacing existing Azure CORS origins."""
import json
import subprocess

base = ["az", "webapp", "config", "appsettings"]
app = ["-g", "rg-after5-dev", "-n", "after5-dev-3q4it6kx3g5q2"]
result = subprocess.run(base + ["list", *app, "--query", "[?starts_with(name, 'AllowedOrigins__')].{name:name,value:value}", "-o", "json"], check=True, capture_output=True, text=True)
settings = json.loads(result.stdout)
if any(s["value"] == "https://localhost" for s in settings):
    print("Android origin already configured.")
elif settings:
    indices = [int(s["name"].rsplit("__", 1)[1]) for s in settings if s["name"].rsplit("__", 1)[1].isdigit()]
    index = max(indices, default=-1) + 1
    subprocess.run(base + ["set", *app, "--settings", f"AllowedOrigins__{index}=https://localhost", "--output", "none"], check=True)
    print("Android origin added; existing origins retained.")
else:
    # Match the checked-in defaults, explicitly keeping web development origin too.
    subprocess.run(base + ["set", *app, "--settings", "AllowedOrigins__0=http://localhost:5173", "AllowedOrigins__1=https://localhost", "--output", "none"], check=True)
    print("Android origin and the existing default origin configured.")
