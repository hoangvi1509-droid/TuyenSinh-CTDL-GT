"""Static regression + reference checks, NOT C# execution."""
from pathlib import Path
import subprocess, sys
root=Path(__file__).resolve().parents[1]
subprocess.run([sys.executable,str(root/'Tools/check_v23.py')],check=True)
def read(p):return (root/p).read_text(encoding='utf8')
lab=read('TuyenSinh.Core/LearningLab.cs');ui=read('TuyenSinh.Web/Components/LearningLabView.razor');home=read('TuyenSinh.Web/Components/Pages/Home.razor');alg=read('TuyenSinh.Core/Algorithms.cs');ds=read('TuyenSinh.Core/Structures.cs')
for topic in ['list','queue','hash','trie','merge','binary','heap','topk','avl','bfs']:
    assert f'new("{topic}",' in lab and f'"{topic}" =>' in lab
for call in ['MergeSortTraced','BinarySearchTraced','PushTraced','PopTraced','PathTraced','AddTraced','FindTraced','PrefixTraced']:
    assert call in lab and (call in alg or call in ds),call
for s in ['LabTreeView Node="frame.Tree"','@onclick="Previous"','@onclick="Next"','@onclick="Last"','@onclick="First"','aria-live="polite"','LearningLab.Run(']:assert s in ui
assert home.count('<LearningLabView />')==1 and '[Authorize(Roles = AdmissionRoles.StaffOrAdmin)]' in home
assert 'LearningLabView' not in read('TuyenSinh.Web/Components/Pages/Candidate.razor')
for banned in ['Dictionary<','HashSet<','Queue<','Stack<','PriorityQueue<','Array.Sort(','.OrderBy(','.Where(']:assert banned not in lab,banned
for forbidden in ['SqliteWorkspaceStore','new AdmissionWorkspace','CandidateWorkspace','DemoAccounts','File.Read','File.Write']:assert forbidden not in lab and forbidden not in ui
assert 'MergeSortTraced(source, compare, null)' in alg and 'BinarySearchTraced(sorted, id, null)' in alg
assert 'PushTraced(value, null)' in alg and 'PopTraced(null)' in alg and 'PathTraced(from,to,null)' in alg
assert 'FindTraced(key, null)' in ds and 'PrefixTraced(query, null)' in ds
assert sum(read(p.relative_to(root)).count('[TestMethod]') for p in (root/'TuyenSinh.Tests').glob('*.cs') if p.name not in ('ExperimentLabTests.cs','AuditV41Tests.cs','IntegrationRc1Tests.cs'))==105
# Independent reference results for the examples (does not execute LearningLab).
def bucket(key):
    h=2166136261
    for c in key:h=((h^ord(c))*16777619)&0xffffffff
    return h%127
first='HS001';second=next(f'HS{i:03}' for i in range(2,1000) if bucket(f'HS{i:03}')==bucket(first))
assert first!=second and bucket(first)==bucket(second)
print(f'Reference hash collision: {first}, {second}, bucket {bucket(first)}')
values=[21,14,28,21,17,25]
assert sorted(enumerate(values,1),key=lambda p:(-p[1],p[0]))==[(3,28),(6,25),(1,21),(4,21),(5,17),(2,14)]
print('Reference merge/ranking: scores 28,25,21,21,17,14; equal scores ordered by ID')
slots=[None]*4;head=count=0;removed=[];wrap=resize=False
for i in range(1,7):
    if i==4:
        removed.append(slots[head]);slots[head]=None;head=(head+1)%len(slots);count-=1
    if count==len(slots):
        slots=[slots[(head+j)%len(slots)] for j in range(count)]+[None]*len(slots);head=0;resize=True
    tail=(head+count)%len(slots);slots[tail]=i;count+=1
    wrap|=head>0 and tail<head
while count:removed.append(slots[head]);head=(head+1)%len(slots);count-=1
assert removed==list(range(1,7)) and wrap and resize
print('Reference circular queue: wrap, resize, FIFO order 1..6')
print('V3.0 static guards OK; 105 MSTest methods present, NOT executed. No .NET SDK in packaging environment.')
