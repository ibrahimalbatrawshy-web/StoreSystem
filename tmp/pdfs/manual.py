from pathlib import Path
import re,json
r=Path('tmp/pdfs')
def read(file):return (r/file).read_text(encoding='utf-8-sig')
def ar(n):return str(n).translate(str.maketrans('0123456789','٠١٢٣٤٥٦٧٨٩'))
web=read('Web.html')
html=web[:web.index('<section')]+'''<style>
.cover .ct {top:32%}.cover .ct h1{font-size:60px}
.cover .ct a{color:#baf474;border-bottom:1px solid;font-weight:800}
.cover .ct p{margin:0 0 14px}
.guide{font-size:19px}
.guide .jumpTo{display:flex;gap:15px;margin:20px 0 30px}
.jumpTo a{background:#133d2b;color:white;padding:22px;border-radius:18px;flex:1}
.jumpTo a+a{background:#103b49}
.jumpTo strong{display:block;color:#baf474;font-size:25px;margin-bottom:8px}
.jumpTo a+a strong{color:#89e4d5}
.jumpTo span{display:block;margin-top:16px;font-weight:750}
.quick{display:flex;gap:26px;align-items:center}
.quick img{width:220px;border:1px solid #dfe5db;border-radius:18px}
.quick h2{font-size:25px;margin-bottom:10px}
.quick a{display:block;padding:10px 0;border-bottom:1px solid #dfe5db;font-weight:750}
.win h1,.win header,.win .path,.win h3{color:#103b49}
.win h3 i{background:#89e4d5}.win tr:first-child{background:#103b49}
footer a{padding:4px 10px}
#p36 figure img{max-height:17em}
</style>
<section class="cover"><img class="logo" src="../../output/brand/Dokkanji.png">
<div class="ct"><p>لصاحب المحل والكاشير ومسؤول المخزن</p><h1>دليل التشغيل <em>المصوّر</em></h1>
<p>الويب وويندوز　 •　 من فتح الوردية لحدّ إقفالها</p><a href="#p2">اختار نسختك　←</a></div>'''+web[web.index('<div class="receipt">'):web.index('<div class="coverfoot">')]+'''<div class="coverfoot">١٢ فصلًا　 /　 ٧٢ درسًا عمليًا　 /　 الويب وويندوز</div></section>
<section id="p2" class="guide"><header><img class="logo" src="../../output/brand/Dokkanji.png"><b>دليل التشغيل المصوّر</b></header><article>
<h1>بتستخدم دكّانجي إزاي؟</h1>
<p class="intro">اضغط على النسخة اللي بتشتغل عليها. كل جزء له فهرس وصور وخطوات خاصة بيه. من أسفل أي صفحة تقدر ترجع هنا أو تفتح فهرس الجزء اللي بتقراه.</p>
<div class="jumpTo">
<a href="#p3"><strong>٠١　الويب</strong>لو بتفتح المتجر من المتصفح أو بتستخدم الوضع المشترك، ابدأ هنا.<span>فهرس الويب　 •　 ص ٣　←</span></a>
<a href="#p41"><strong>٠٢　ويندوز</strong>لو بتستخدم البرنامج المستقل على جهاز المحل، ابدأ هنا.<span>فهرس ويندوز　 •　 ص ٤١　←</span></a>
</div>
<div class="quick"><img src="cart-new.png"><div><h2>أول مرة تبيع؟</h2>
<p>في سلة الويب، حرّك قائمة الأصناف لمراجعة البنود. الإجمالي ونوع الفاتورة وزر الدفع بيفضلوا قدامك. اختار طريقة الدفع قبل تأكيد البيع.</p>
<a href="#p17">أول فاتورة على الويب　 •　 ص ١٧</a>
<a href="#p55">أول فاتورة على ويندوز　 •　 ص ٥٥</a>
<a href="#p36">خصوصية الويب　 •　 ص ٣٦</a>
<a href="#p75">فحص أجهزة ويندوز　 •　 ص ٧٥</a>
</div></div>
<div class="note">استخدم بيانات تدريب وأسماء وهمية قبل أول وردية فعلية. الديمو مؤقت، وقاعدة برنامج ويندوز المستقل ما بتتزامنش تلقائيًا مع خادم المتجر.</div></article>
<footer><a href="#p3">الويب</a><span>اختيار النسخة</span><a href="#p41">ويندوز</a><b>٢ / ٧٨</b></footer></section>'''
for k,off in [('Web',1),('Windows',39)]:
 s=read(k+'.html').split('</section>',1)[1]
 s=re.sub(r'(id="p|href="#p)([0-9]+)',lambda m:m[1]+str(int(m[2])+off),s)
 s=re.sub(r'(<a href="#p(\d+)"><span>[^<]+</span><b>)[٠-٩]+',lambda m:m[1]+ar(m[2]),s)
 s=re.sub(r'<b>([٠-٩]+) / ٣٩</b>',lambda m:'<b>'+ar(int(m[1])+off)+' / ٧٨</b>',s)
 s=s.replace('<footer>','<footer><a href="#p2">اختيار النسخة</a>').replace('فهرس الدليل','فهرس '+('الويب' if k=='Web' else 'ويندوز'))
 if k=='Windows':
  s=s.replace('<section id="p','<section id="p').replace('class="lesson"','class="lesson win"').replace('class="toc"','class="toc win"').replace('في صفحة ٣٦','في صفحة ٧٥').replace('لصفحة ٥ ','لصفحة ٤٤ ')
 else:
  s=s.replace('src="privacy.png"','src="policy-new.png"').replace('رمز الكوكيز جنب زر اللغة','إعدادات الكوكيز بجوار اللغة').replace('إعدادات الكوكيز بتشرح إيه اللي بيتحفظ على جهازك. تقدر تكمّل من غير اختيار تذكّر اللغة للزيارات الجاية.','اضغط «التفاصيل» في الإشعار. بعد حفظ اختيارك هتختفي الأيقونة ويظهر مكانها رابط «الخصوصية». لو قفلت الإشعار من غير اختيار، الأيقونة هتفضل موجودة.')
 html+=s
assert html.count('<section ')==78
(r/'Full.html').write_text(html,encoding='utf8')
js=read('Web.cjs')
(r/'Full.cjs').write_text(js[:js.index('const ar=')]+js[js.index(';(async()=>'):].replace('Web.html','Full.html').replace('Web-inside','Full-inside'),encoding='utf8')
