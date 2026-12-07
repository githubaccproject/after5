"""Enter database URLs privately and save them directly to After5 Key Vault."""
import getpass, os, subprocess, tempfile
from urllib.parse import urlsplit, unquote

def parse(value, pooled):
    u=urlsplit(value.strip()); host=u.hostname or ''
    if u.scheme not in ('postgres','postgresql') or not host.endswith('.neon.tech') or not u.username or not u.password or not u.path.strip('/') or ('-pooler.' in host)!=pooled:
        raise ValueError()
    user,password,db=map(unquote,(u.username,u.password,u.path.lstrip('/')))
    values={'Host':host,'Port':str(u.port or 5432),'Database':db,'Username':user,'Password':password,'SSL Mode':'VerifyFull','Channel Binding':'Require','Pooling':'true','Minimum Pool Size':'0','Maximum Pool Size':'10','Connection Idle Lifetime':'60','Timeout':'30','Command Timeout':'30'}
    result=';'.join(k+'="'+v.replace('"','""')+'"' for k,v in values.items())
    return result,(host.replace('-pooler.','.'),user,password,db)

def main():
    if not os.isatty(0): raise ValueError()
    direct,a=parse(getpass.getpass('Direct Neon URL (hidden): '),False)
    pooled,b=parse(getpass.getpass('Pooled Neon URL (hidden): '),True)
    if a!=b: raise ValueError()
    for name,value in [('database-migration-connection',direct),('database-connection',pooled)]:
        fd,path=tempfile.mkstemp(prefix='after5-neon-')
        try:
            with os.fdopen(fd,'w') as f: f.write(value)
            subprocess.run(['az','keyvault','secret','set','--vault-name','kv-a5-3q4it6kx3g5q2','--name',name,'--file',path,'--output','none'],check=True,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
        finally: os.unlink(path)
    print('Database connections saved to After5 Key Vault.')
if __name__=='__main__':
    try: main()
    except (ValueError,OSError,subprocess.CalledProcessError): raise SystemExit('Connection setup failed. Check URL formats and Key Vault access.') from None
