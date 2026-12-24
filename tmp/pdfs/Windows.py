from pathlib import Path
from pypdf import PdfReader,PdfWriter
from reportlab.pdfgen.canvas import Canvas
from reportlab.lib.colors import HexColor
import io,json
path=Path('tmp/pdfs')
data=json.loads((path/'Windows.json').read_text(encoding='utf8'))
doc=PdfReader(path/'Windows-inside.pdf'); assert len(doc.pages)==39
w,h=map(float,[doc.pages[0].mediabox.width,doc.pages[0].mediabox.height])
buf=io.BytesIO()
c=Canvas(buf,pagesize=(w,h))
for n in range(39):
 if n:
  c.setFillColor(HexColor('#123d2b'));c.rect(0,h-4,w,4,fill=1,stroke=0)
  if n>=3:
   i=(n-3)//6
   for j in range(6):
    c.setFillColor(HexColor('#2b7753' if i==j else '#d5e8db'))
    c.roundRect(0,h-120-40*j,6,34,2,fill=1,stroke=0)
 c.showPage()
c.save();buf.seek(0)
layers=PdfReader(buf)
out=PdfWriter(clone_from=doc)
for i,p in enumerate(out.pages):
 if i:p.merge_page(layers.pages[i])
out.add_metadata({'/Title':'دكّانجي | دليل استخدام ويندوز','/Author':'Dokkanji','/Subject':'دليل التشغيل المصوّر لصاحب المحل والكاشير ومسؤول المخزن'})
out.add_outline_item('الفهرس',1)
for i,g in enumerate(data['groups']):
 parent=out.add_outline_item(g,3+6*i)
 for p in data['pages'][6*i:6*i+6]:out.add_outline_item(p['title'],p['n']-1,parent=parent)
target='output/pdf/Dokkanji-Windows-AR.pdf'
with open(target,'wb') as f:out.write(f)
check=PdfReader(target);print(len(check.pages),len(check.outline),len(check.named_destinations))
links=[a.get_object() for p in check.pages for a in p.get('/Annots',[])]
print(len(links),links[0].get('/Dest'),links[0].get('/A'))
print('bytes',Path(target).stat().st_size)


assert len(check.pages)==39 and len(check.named_destinations)==38 and all(a["/Dest"] in check.named_destinations for a in links if "/Dest" in a)
