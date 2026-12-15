#!/usr/bin/env python3
"""Run in Azure Cloud Shell AFTER deploying this release. No plaintext passwords are saved."""
import base64
import getpass
import hashlib
import json
import os
import re
import secrets
import subprocess
import tempfile

RG = "rg-after5-dev"
APP = "after5-dev-3q4it6kx3g5q2"
VAULT = "kv-a5-3q4it6kx3g5q2"
SECRET = "play-review-accounts"


def az(*args, capture=False):
    return subprocess.run(["az", *args], check=True, text=True, capture_output=capture)


def main():
    accounts = []
    for role, suggested in [("Parent", "review.learner"), ("Tutor", "review.tutor")]:
        username = input(f"{role} username [{suggested}]: ").strip() or suggested
        if not re.fullmatch(r"[A-Za-z0-9._@-]{3,100}", username):
            raise SystemExit("Use 3–100 letters, numbers, dots, underscores, @ or hyphens.")
        password = getpass.getpass(f"New password for {username} (16–200 characters): ")
        if not 16 <= len(password) <= 200:
            raise SystemExit("Use a unique password with 16–200 characters.")
        if password != getpass.getpass("Confirm password: "):
            raise SystemExit("Passwords do not match. No configuration was changed.")
        salt = secrets.token_bytes(16)
        derived = hashlib.pbkdf2_hmac("sha256", password.encode(), salt, 600000, dklen=32)
        verifier = "pbkdf2-sha256:600000:" + base64.b64encode(salt).decode() + ":" + base64.b64encode(derived).decode()
        accounts.append({"username": username, "role": role, "passwordHash": verifier})
        del password
    if accounts[0]["username"].upper() == accounts[1]["username"].upper():
        raise SystemExit("Use different usernames. No configuration was changed.")
    # NamedTemporaryFile is mode 0600; only salted hashes are written, never passwords.
    with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", suffix=".json", delete=False) as f:
        path = f.name
        json.dump(accounts, f)
    try:
        az("keyvault", "secret", "set", "--vault-name", VAULT, "--name", SECRET,
           "--file", path, "--encoding", "utf-8", "--output", "none")
    finally:
        os.unlink(path)
    vault_uri = az("keyvault", "show", "--name", VAULT, "--query", "properties.vaultUri", "-o", "tsv", capture=True).stdout.strip()
    reference = f"@Microsoft.KeyVault(SecretUri={vault_uri}secrets/{SECRET})"
    az("webapp", "config", "appsettings", "set", "-g", RG, "-n", APP,
       "--settings", "Review__Enabled=true", f"Review__Accounts={reference}", "--output", "none")
    app_id = az("webapp", "show", "-g", RG, "-n", APP, "--query", "id", "-o", "tsv", capture=True).stdout.strip()
    az("rest", "--method", "post", "--url",
       f"https://management.azure.com{app_id}/config/configreferences/appsettings/refresh?api-version=2022-03-01", "--output", "none")
    az("webapp", "restart", "-g", RG, "-n", APP)
    print("Review accounts configured. Startup migrations provision them; check /health/ready.")
    print("Enter these usernames and the passwords you chose privately in Play Console > App access:")
    for account in accounts:
        print(f"  {account['username']}: select {'Learner' if account['role'] == 'Parent' else 'Tutor'}")
    print("No Google account, OTP, or administrator password is required. Do not post the passwords in chat.")


if __name__ == "__main__":
    try:
        main()
    except (subprocess.CalledProcessError, KeyboardInterrupt):
        raise SystemExit("Setup stopped. Fix the reported Azure error and rerun; no plaintext password was saved.")
