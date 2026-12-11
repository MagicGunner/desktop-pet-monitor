"""Original geometric mascot, released under MIT with this project. No external art."""
from pathlib import Path
import json, math, struct, zlib
root = Path(__file__).resolve().parents[1] / 'assets/pets/orbit'
root.mkdir(parents=True, exist_ok=True)
states = ['Idle','Walk','Sleep','Thinking','Working','Happy','Warning','Interaction']
def png(path, phase, state):
    w=h=128
    data=bytearray()
    for y in range(h):
        data.append(0)
        for x in range(w):
            yy=y-int(math.sin(phase)*3)
            c=(0,0,0,0)
            if ((x-64)/46)**2+((yy-66)/43)**2<1: c=(123,211,207,255) if state!='Warning' else (255,181,91,255)
            if (x-43)**2+(yy-62)**2<20 or (x-85)**2+(yy-62)**2<20: c=(24,35,52,255)
            if state=='Sleep' and 57<yy<65 and (35<x<51 or 77<x<93): c=(24,35,52,255)
            if 58<x<71 and 77<yy<81: c=(24,35,52,255)
            if (x-34)**2+(yy-76)**2<30 or (x-94)**2+(yy-76)**2<30: c=(239,158,172,255)
            data.extend(c)
    def chunk(t,d): return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(data))+chunk(b'IEND',b''))
actions={}
for state in states:
    (root/state).mkdir(exist_ok=True)
    frames=[]
    for n in range(8):
        p=f'{state}/{n:03}.png'; png(root/p,n*math.pi/4,state); frames.append(p)
    actions[state]={'fps':8,'loop':state not in ['Happy','Interaction'],'frames':frames}
(root/'pet.json').write_text(json.dumps({'name':'Orbit','width':180,'height':180,'actions':actions},indent=2))
