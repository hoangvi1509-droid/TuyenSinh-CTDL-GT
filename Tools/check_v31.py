"""Static guards and independent reference model, not execution of C# algorithms."""
from pathlib import Path
import sys, subprocess, random, re
root=Path(__file__).resolve().parents[1]
subprocess.run([sys.executable,str(root/'Tools/check_v30.py')],check=True)
def read(p):return (root/p).read_text(encoding='utf8')
core=read('TuyenSinh.Core/ExperimentLab.cs');ui=read('TuyenSinh.Web/Components/ExperimentLabView.razor');home=read('TuyenSinh.Web/Components/Pages/Home.razor')
for x in ['ApplicantAlgorithms.MergeSort','ExperimentSort.Quick','ExperimentSort.Heap','ApplicantAlgorithms.BinarySearch','new IdIndex()','Stopwatch.GetTimestamp()','ValidSort(sorted,data)','ReferenceEquals(results[i],expected[i])','Median(searchTimes[k])','Median(setupTimes[k])','ExperimentScenario.EqualScores','CultureInfo.InvariantCulture']:
    assert x in core,x
for x in ['Dictionary<','HashSet<','PriorityQueue<','Array.Sort(','.OrderBy(','.Where(','SqliteWorkspaceStore','AdmissionWorkspace']:
    assert x not in core,x
assert 'ExperimentLab.Run(options)' in ui and 'ExperimentLab.Csv(report)' in ui and 'row.Correct' in ui
assert len(re.findall(r'@TabClass\(\d+\)',home))==10
assert 'TabClass(9)' in home and 'else if(tab == 9)' in home and '<ExperimentLabView />' in home and '[Authorize(Roles = AdmissionRoles.StaffOrAdmin)]' in home
assert 'ExperimentLabView' not in read('TuyenSinh.Web/Components/Pages/Candidate.razor')
assert 'exportExperimentCsv' in read('TuyenSinh.Web/wwwroot/app.js')
assert sum(p.read_text().count('[TestMethod]') for p in (root/'TuyenSinh.Tests').glob('*.cs') if p.name not in ('AuditV41Tests.cs','IntegrationRc1Tests.cs'))==116
# Python translations of partition and sift logic. Not a C# runtime check.
def quick(a):
    a=a[:]
    def sort(lo,hi):
        while lo<hi:
            pivot=a[lo+(hi-lo)//2];lt=i=lo;gt=hi
            while i<=gt:
                if a[i]<pivot:a[lt],a[i]=a[i],a[lt];lt+=1;i+=1
                elif a[i]>pivot:a[i],a[gt]=a[gt],a[i];gt-=1
                else:i+=1
            if lt-lo<hi-gt:sort(lo,lt-1);lo=gt+1
            else:sort(gt+1,hi);hi=lt-1
    sort(0,len(a)-1);return a
def heap(a):
    a=a[:]
    def sift(root,count):
        while root<count//2:
            child=root*2+1
            if child+1<count and a[child]<a[child+1]:child+=1
            if a[root]>=a[child]:return
            a[root],a[child]=a[child],a[root];root=child
    for i in range(len(a)//2-1,-1,-1):sift(i,len(a))
    for end in range(len(a)-1,0,-1):a[0],a[end]=a[end],a[0];sift(0,end)
    return a
rng=random.Random(42);cases=0
for n in [0,1,2,3,7,16,100,257,1000,20000]:
    base=[(-rng.randrange(101),f'LAB{i:06}') for i in range(n)]
    for a in [base,sorted(base),sorted(base,reverse=True),[(-80,f'LAB{i:06}') for i in range(n)],[0]*n]:
        expected=sorted(a);assert quick(a)==expected and heap(a)==expected;cases+=1
print(f'Independent Python partition/sift reference: {cases} cases (0–20000), OK; not C# execution.')
print('V3.1 static guards OK; 116 MSTest methods present, not executed. Runtime timings intentionally not fabricated.')
