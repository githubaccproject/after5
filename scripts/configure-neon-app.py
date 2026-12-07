"""Configure an existing After5 app using secret references, without rotating keys."""
import json
import os
import subprocess
import tempfile

admin_phone = os.environ.get('AFTER5_ADMIN_PHONE', '')
if not admin_phone.startswith('+91') or len(admin_phone) != 13:
    raise SystemExit('Set AFTER5_ADMIN_PHONE to the bootstrap administrator number.')
app = 'after5-dev-3q4it6kx3g5q2'
vault = 'https://kv-a5-3q4it6kx3g5q2.vault.azure.net/secrets/'
def reference(name):
    return '@Microsoft.KeyVault(SecretUri=' + vault + name + '/)'
settings = {
    'ASPNETCORE_ENVIRONMENT': 'Production',
    'ASPNETCORE_FORWARDEDHEADERS_ENABLED': 'true',
    'Database__Provider': 'Postgres',
    'ConnectionStrings__Database': reference('database-connection'),
    'ConnectionStrings__MigrationDatabase': reference('database-migration-connection'),
    'Jwt__Key': reference('jwt-key'),
    'Security__OtpKey': reference('otp-key'),
    'Security__DocumentKey': reference('document-key'),
    'Security__ScanWebhookSecret': reference('scan-webhook-secret'),
    'Sms__Provider': 'Msg91', 'Sms__AuthKey': '', 'Sms__TemplateId': '',
    'Bootstrap__AdminPhone': admin_phone,
    'Bootstrap__AdminName': 'After5 administrator',
    'Storage__Endpoint': 'https://sta53q4it6kx3g5q2.blob.core.windows.net/',
    'Storage__Container': 'tutor-documents',
    'ServiceBus__Namespace': 'sb-' + app + '.servicebus.windows.net',
    'ServiceBus__Queue': 'after5-events',
    'AllowedOrigins__0': 'https://after5tutors.in',
    'AllowedOrigins__1': 'https://www.after5tutors.in',
    'AllowedOrigins__2': 'https://' + app + '.azurewebsites.net',
    'AllowedOrigins__3': 'https://localhost',
    'WEBSITE_RUN_FROM_PACKAGE': '1',
    'Outbox__PollIntervalSeconds': '900',
}
fd, path = tempfile.mkstemp(prefix='after5-app-references-')
try:
    with os.fdopen(fd, 'w') as f:
        json.dump(settings, f)
    subprocess.run(['az', 'webapp', 'config', 'appsettings', 'set', '-g', 'rg-after5-dev', '-n', app, '--settings', '@' + path, '--output', 'none'], check=True)
finally:
    os.unlink(path)
