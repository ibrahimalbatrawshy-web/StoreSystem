from pathlib import Path
import json,io
from pypdf import PdfReader,PdfWriter
from reportlab.pdfgen.canvas import Canvas
from reportlab.lib.colors import HexColor
root=Path('tmp/pdfs')
doc=PdfReader(root/'Full-inside.pdf')
assert len(doc.pages)==78
out=PdfWriter(clone_from=doc)
buf=io.BytesIO()
w,h=map(float,[doc.pages[0].mediabox.width,doc.pages[0].mediabox.height])
c=Canvas(buf,pagesize=(w,h))
for n in range(1,79):
 if n>1:
  c.setFillColor(HexColor('#103b49' if n>=41 else '#133d2b'));c.rect(0,h-4,w,4,fill=1,stroke=0)
  if 5<=n<=40 or n>=43:
   g=(n-(43 if n>=43 else 5))//6
   for j in range(6):
    c.setFillColor(HexColor(('#137477' if n>=43 else '#287451') if g==j else '#dfe9e2'))
    c.roundRect(0,h-120-40*j,6,34,2,fill=1,stroke=0)
 c.showPage()
c.save();buf.seek(0)
layers=PdfReader(buf)
for i in range(1,78):out.pages[i].merge_page(layers.pages[i])
out.add_metadata({'/Title':'دكّانجي | دليل التشغيل المصوّر للويب وويندوز','/Author':'Dokkanji'})
out.add_outline_item('اختيار النسخة',1)
for k,title,offset in [('Web','الويب',1),('Windows','ويندوز',39)]:
 data=json.loads((root/(k+'.json')).read_text(encoding='utf8'))
 part=out.add_outline_item(title,1+offset)
 for j,g in enumerate(data['groups']):
  group=out.add_outline_item(g,3+offset+j*6,parent=part)
  for p in data['pages'][j*6:j*6+6]:
   out.add_outline_item(p['title'],p['n']-1+offset,parent=group)
target=Path('output/pdf/Dokkanji-Complete-Guide-AR.pdf')
with target.open('wb') as f:out.write(f)
r=PdfReader(target)
names=r.named_destinations
print(len(r.pages),len(names),target.stat().st_size)
assert len(names)==77
for key,value in names.items():assert r.get_destination_page_number(value)==int(key.split("p")[-1])-1
links=[a.get_object() for p in r.pages for a in p.get('/Annots',[])]
assert all(a['/Dest'] in names for a in links if '/Dest' in a)
print(len(links),'links verified')


