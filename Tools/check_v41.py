"""Static regression checks, NOT a C# compiler or security certification."""
from pathlib import Path
import sys,subprocess,shutil
r=Path(__file__).resolve().parents[1]
subprocess.run([sys.executable,str(r/'Tools/check_v31.py')],check=True)
def read(p): return (r/p).read_text(encoding='utf8')
core=read('TuyenSinh.Core/AdmissionWorkspace.cs');exam=read('TuyenSinh.Core/Exam2026.cs');ui=read('TuyenSinh.Web/Components/Pages/Home.razor')
assert core.index('if(!IdentityAvailable(a))') < core.index('verification.Consume(a.Id,d.Phone)')
for token in ['CopyApplicant(a)','return CopyApplicant(node.Value)','recomputed.Items[i].Matches','a.Check.Items[i]!=latest.Items[i]','!ws.IdentityAvailable(a)','evidence.Extended?.ValidateShape()']:
    assert token in core, token
assert 'new[]{Marks,Term1Marks,Term2Marks,ReassessmentMarks}' in exam
for token in ['otpDraft=DraftKey(draft)','otpDraft!=DraftKey(a)','DraftVerified()','if(dirty)throw new InvalidOperationException','CHƯA lưu kết quả vào SQLite']:
    assert token in ui,token
assert 'V4.1' in ui or 'V4.2 RC1' in ui
assert sum(p.read_text().count('[TestMethod]') for p in (r/'TuyenSinh.Tests').glob('*.cs') if p.name!='IntegrationRc1Tests.cs')==127
assert (r/'TuyenSinh.Tests/AuditV41Tests.cs').read_text().count('[TestMethod]')==11
print('V4.1 static guards: identity uniqueness before OTP consumption, copy boundaries, review consistency, grade shape, draft OTP, save status: OK.')
print('127 MSTest methods present (116 baseline + 11 new); not executed by this script.')
print('dotnet executable:',shutil.which('dotnet') or 'NOT AVAILABLE; build/runtime not verified')
