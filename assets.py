"""Rebuild the pixel sprite and Windows icon with Pillow."""
from pathlib import Path
from struct import pack
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parent
tile = Image.new('RGBA', (32, 32))
d = ImageDraw.Draw(tile)
ink = '#311929'
d.polygon([(0,11),(7,4),(30,4),(31,5),(31,20),(24,27),(1,27),(0,26)], ink)
d.polygon([(2,11),(8,5),(29,5),(23,11)], '#ffbf73')
d.polygon([(24,12),(30,6),(30,19),(24,25)], '#aa3440')
d.line((25,12,30,7), '#e75839')
for x in (6,13,20):
    d.polygon([(x,9),(x+2,7),(x+6,7),(x+4,9)], '#833039')
    d.line((x+1,9,x+4,9), '#df633d')
d.rectangle((1,12,23,26), '#cf4032')
d.rectangle((1,12,23,24), '#ff7947')
d.line((2,12,22,12), '#ffe195')
for x in (6,16):
    d.rectangle((x,16,x+2,19), ink)
    d.point((x,16), '#fff4de')
for x in (3,19):
    d.rectangle((x,20,x+2,21), '#f34a4e')
d.line([(10,20),(10,21),(11,22),(13,22),(14,21),(14,20)], ink)
for x,y in [(2,15),(19,23),(14,14),(7,24),(27,16),(25,21)]:
    d.line((x,y,x+1,y), '#e65a34')

sizes = (16,24,32,48,64,128,256)
offset = 6 + 16*len(sizes)
header = pack('<HHH',0,1,len(sizes))
data = b''
for n in sizes:
    sprite = tile.resize((n,n),Image.Resampling.NEAREST)
    flip = sprite.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    pixels = flip.tobytes('raw','BGRA')
    mask = flip.getchannel('A').point(lambda a: 255-a).convert('1')
    bits = mask.tobytes('raw','1',4*((n+31)//32))
    dib = pack('<IiiHHIIiiII',40,n,n*2,1,32,0,len(pixels),0,0,0,0)+pixels+bits
    header += pack('<BBBBHHII',n%256,n%256,0,0,1,32,len(dib),offset+len(data))
    data += dib
sprite.save(root/'Kirpich.png')
(root/'Kirpich.ico').write_bytes(header+data)
