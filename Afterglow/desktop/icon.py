# Zet logo0/1/2.png (uit icon.cjs) om naar icon.ico en icon.png. Gebruik: python icon.py <map met de png's>
import sys, io, struct
from PIL import Image
im=[Image.open(f'{sys.argv[1]}/logo{k}.png').convert('RGBA') for k in range(3)]
out=[]
for q in (16,20,24,32,40,48,64,128,256):
    b=io.BytesIO(); im[2 if q<=24 else 1 if q<=48 else 0].resize((q,q),Image.LANCZOS).save(b,'PNG'); out.append((q,b.getvalue()))
o=6+16*len(out); head=struct.pack('<HHH',0,1,len(out)); data=b''
for q,b in out: head+=struct.pack('<BBBBHHII',q%256,q%256,0,0,1,32,len(b),o+len(data)); data+=b
open('icon.ico','wb').write(head+data); im[0].resize((256,256),Image.LANCZOS).save('icon.png'); im[0].resize((256,256),Image.LANCZOS).save('../app/icon.png')
