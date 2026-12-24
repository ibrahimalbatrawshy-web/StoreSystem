from pathlib import Path
from PIL import Image
o=Image.new('RGB',(8*118,10*166),'#ddd')
for j,k in enumerate(['Web','Windows']):
 for i,f in enumerate(sorted(Path('tmp/pdfs').glob(k+'-view-*.png'))):
  o.paste(Image.open(f),(i%8*118,(j*5+i//8)*166))
o.save('tmp/pdfs/both.png')
