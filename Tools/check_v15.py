"""Kiểm tra tĩnh, fixture OCR và tham chiếu hình học độc lập. Không chạy C#."""
from pathlib import Path
import json, xml.etree.ElementTree as ET, csv, unicodedata, subprocess, shutil
from decimal import Decimal
root=Path(__file__).resolve().parents[1]
for p in root.rglob('*.csproj'): ET.parse(p)
for p in root.rglob('*.json'): json.loads(p.read_text(encoding='utf-8-sig'))
print('XML/JSON: OK')
if shutil.which('node'):
    subprocess.run(['node','--check',str(root/'TuyenSinh.Web/wwwroot/app.js')],check=True)
    print('JS syntax: OK')

def fold(s):
    return ''.join(c for c in unicodedata.normalize('NFD',s.lower().replace('đ','d').replace('ð','d')) if c.isalnum())
def words(name):
    with (root/'Data/OcrDemo'/name).open(encoding='utf8') as f:
        return [(float(w['left'])+float(w['width'])/2,float(w['top'])+float(w['height'])/2,float(w['conf']),fold(w['text']),w['text']) for w in csv.DictReader(f,delimiter='\t') if w['level']=='5' and w['text']]
def cell(ws,x,y,r):
    hit=[w for w in ws if abs(w[0]-x)<r and abs(w[1]-y)<12 and w[2]>=60]
    return Decimal(hit[0][4]) if len(hit)==1 else None
# Independent expected positions on the synthetic fixtures, not a substitute for GradeTableOcrTests.
w=words('Bang_HKI_gia_lap.tsv')
assert [cell(w,1440,y,90) for y in [190,255,320,385]]==[Decimal('8.6'),Decimal('8.5'),Decimal('8.3'),None]
print('HK I fixture reference: 3 average values; 1 empty row')
w=words('Bang_CaNam_gia_lap.tsv')
actual=[[cell(w,x,y,80) for x in [520,700,880]] for y in [270,350,430]]
assert actual==[[Decimal('7.2'),Decimal('8.1'),Decimal('7.8')],[Decimal('6.0'),None,Decimal('7.0')],[Decimal('8.2'),Decimal('8.8'),Decimal('8.6')]]
print('Annual fixture reference: 8 grades; 1 empty cell; reassessment outside columns')
assert len(list(root.rglob('*.sln')))==1
cs=(root/'TuyenSinh.Core/GradeTableOcr.cs').read_text()
assert 'ExtractSemesterReport' in cs and 'ExtractAnnualTable' in cs and 'SingleNumber' in cs
assert 'Dictionary<' not in cs and 'Array.Sort(' not in cs and '.OrderBy(' not in cs
assert 'new($"t1-{i}"' in cs
print('Source guards: OK; MSTest/Build still required')
