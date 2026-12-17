"""Static and SQL regression checks. Not a replacement for .NET tests."""
from pathlib import Path
import subprocess, sys
root=Path(__file__).resolve().parents[1]
subprocess.run([sys.executable,str(root/'Tools/check_v22.py')],check=True)
def read(name):return (root/name).read_text(encoding='utf-8')
candidate=read('TuyenSinh.Web/Components/Pages/Candidate.razor')
fields=read('TuyenSinh.Web/Components/ExamFormFields.razor')
archive=read('TuyenSinh.Web/Components/DocumentArchive.razor')
helper=read('TuyenSinh.Web/Services/PortalChecklist.cs')
home=read('TuyenSinh.Web/Components/Pages/Home.razor')
assert all(x in candidate for x in ['VisibleStep="step"','step!=5','RegistrationRules.Validate','step==5){otp=new()','disabled="@formOpen"','view.Rounds[^1]','Portal.Submit(actor,view.Version','Portal.Supplement(actor,view.Version'])
assert all(f'VisibleStep != 0 && VisibleStep != {i}' in fields for i in (2,3,4))
assert 'CandidateMode && listAvailable' in archive and 'PortalChecklist.Build(Applicant, rows)' in archive
assert 'doc.ApplicantId!=applicant.Id' in helper and 'doc.Revision==applicant.Revision' in helper and 'doc.Revision<applicant.Revision' in helper
assert 'QueuePreview()' in home and 'ids.Length&&i<5' in home and 'if(Accounts.IsAdmin(actor))' in home
assert 'v22' in read('TuyenSinh.Web/Program.cs')
assert sum(p.read_text().count('[TestMethod]') for p in (root/'TuyenSinh.Tests').glob('*.cs') if p.name not in ('LearningLabTests.cs','ExperimentLabTests.cs','AuditV41Tests.cs','IntegrationRc1Tests.cs'))==92
print('V2.3: 5-step form, OTP stage guards, progress, revision-aware checklist, role-aware desk: source checks OK. 92 test methods present (not executed).')
