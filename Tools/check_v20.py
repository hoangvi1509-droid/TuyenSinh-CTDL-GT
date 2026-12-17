"""Kiểm tra tĩnh và mô hình tham chiếu FIFO độc lập; không chạy C# hay Blazor."""
from pathlib import Path
import subprocess, sys, re
root=Path(__file__).resolve().parents[1]
subprocess.run([sys.executable,str(root/'Tools/check_v15.py')],check=True)
core=(root/'TuyenSinh.Core/AdmissionWorkspace.cs').read_text()
ui=(root/'TuyenSinh.Web/Components/Pages/Home.razor').read_text()
assert all(x in core for x in ['ResubmitEvidence','ReviewHistory','ApplicantTimeline','ReviewRounds=ReviewHistory()', 'Revision=checked(previous.Revision+1)', 'queue.Remove(a.Id); queue.Enqueue(a.Id)', 'entry.Time!=round.Time'])
assert 'verification.Consume(a.Id,d.Phone)' in core
assert all(x in ui for x in ['tab == 8','ResubmitTracked','LatestRound(selected.Id)','ShowSavedCheck','reviewNote','workspace.ReviewHistory(selected.Id)'])
assert 'Go(8);trackerFilter="all";trackerQuery="";SelectTracked(a.Id)' in ui
nav_count=len(re.findall(r'@TabClass\(\d+\)',ui))
assert nav_count>=9
count=sum(len(re.findall(r'\[TestMethod\]',p.read_text())) for p in (root/'TuyenSinh.Tests').glob('*.cs'))
assert count>=69
print(f'V2.0 source guards: OK; {nav_count} navigation entries; {count} MSTest methods present')
# Reference workflow for expected ordering and history, not a C# test.
q=['HS037','HS038']; history=[]; statuses={x:'Pending' for x in q}; revisions={x:1 for x in q}
for outcome in ['NeedsCorrection']:
    a=q.pop(0); statuses[a]=outcome; history.append((a,revisions[a],outcome))
a='HS037'; assert statuses[a]=='NeedsCorrection';statuses[a]='Pending';q.append(a)
assert q==['HS038','HS037'] and len(set(q))==len(q)
for outcome in ['Verified','Verified']:
    a=q.pop(0); statuses[a]=outcome;history.append((a,revisions[a],outcome))
assert not q and history==[('HS037',1,'NeedsCorrection'),('HS038',1,'Verified'),('HS037',1,'Verified')]
print('Reference FIFO: failed review → supplement → tail → verified; old round preserved')
print('Build Release / MSTest / Blazor: NOT RUN (requires .NET 8 SDK)')
