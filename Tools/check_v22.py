"""Source/fixture regression guards only; not a C# compile or security certification."""
from pathlib import Path
import sys, subprocess, zipfile, hashlib
root=Path(__file__).resolve().parents[1]
subprocess.run([sys.executable,str(root/'Tools/check_v21.py')],check=True)
def text(path):return (root/path).read_text(encoding='utf-8')
program=text('TuyenSinh.Web/Program.cs'); auth=text('TuyenSinh.Web/Services/DemoAccounts.cs'); pages=text('TuyenSinh.Web/Services/AuthPages.cs'); portal=text('TuyenSinh.Web/Services/CandidateWorkspace.cs'); home=text('TuyenSinh.Web/Components/Pages/Home.razor'); candidate=text('TuyenSinh.Web/Components/Pages/Candidate.razor'); docs=text('TuyenSinh.Web/Components/DocumentArchive.razor')
for s in ['AddCookie','AddAuthorization','UseAuthentication();app.UseAuthorization()','OnValidatePrincipal','IsLoopback','HttpOnly=true','SameSiteMode.Strict','RequireRateLimiting','v22','AddCascadingAuthenticationState']:
    assert s in program,s
assert 'AuthorizeRouteView' in text('TuyenSinh.Web/Components/Routes.razor')
assert '[Authorize(Roles = AdmissionRoles.StaffOrAdmin)]' in home
assert '[Authorize(Roles = AdmissionRoles.Candidate)]' in candidate
assert 'Accounts.RequireAdmin(actor);var empty=' in home and 'Accounts.RequireAdmin(actor);await JS.' in home
assert 'AdmissionRoles.IsReservedId(rId)' in home
assert 'Rfc2898DeriveBytes.Pbkdf2' in auth and 'FixedTimeEquals' in auth and 'GetBytes(32)' in auth
assert 'sessions.RemoveAll(s=>s.Id==sid)' in auth and 's.Until<=now' in auth
assert pages.count('ValidateRequestAsync(c)')==2 and 'SignOutAsync' in pages
assert 'RequireCandidate(user)' in portal and 'proposed.Id!=own.ApplicantId' in portal and 'detail.Phone!=own.Phone' in portal
assert 'Project(saved,own.ApplicantId)' in portal and 'ws.ReviewHistory(id),ws.ApplicantTimeline(id)' in portal
assert 'ResubmitEvidence(own.ApplicantId,note)' in portal and 'store.Save(saved.Workspace,expected)' in portal
assert 'SqliteWorkspaceStore' not in candidate and 'CandidateMode="true"' in candidate and 'Portal.Submit(actor,view.Version' in candidate
assert 'Accounts.RequireDocument(actor,Applicant.Id)' in docs and 'Accounts.RequireDocument(actor,id);Store.AddDocument' in docs and 'staffOnly:true);Store.SaveOcr' in docs
count=sum(p.read_text().count('[TestMethod]') for p in (root/'TuyenSinh.Tests').glob('*.cs'))
assert count>=87,count
print('V2.2 source guards: role routes, credential hashing, session checks, CSRF, reserved IDs, scoped candidate service, document checks, at least 87 MSTest methods present: OK')
print('NOTE: HTTP/circuit authorization tests and all C# tests require actual .NET runtime. Not run here.')
