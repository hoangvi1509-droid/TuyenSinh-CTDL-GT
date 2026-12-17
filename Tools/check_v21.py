"""Kiểm tra tĩnh và chạy đúng DDL/SQL của kho với SQLite Python. Không thay thế MSTest .NET."""
from pathlib import Path
import sqlite3, tempfile, subprocess, sys, re, json
root=Path(__file__).resolve().parents[1]
subprocess.run([sys.executable,str(root/'Tools/check_v20.py')],check=True)
source=(root/'TuyenSinh.Web/Services/SqliteWorkspaceStore.cs').read_text()
schema=source.split('public const string Schema = """',1)[1].split('""";',1)[0]
with tempfile.TemporaryDirectory() as tmp:
    db=Path(tmp)/'test.sqlite3'
    c=sqlite3.connect(db);c.execute('PRAGMA foreign_keys=ON');c.executescript(schema)
    c.execute('INSERT INTO workspace(id,version,snapshot) VALUES(1,1,?)',(json.dumps({'Pending':['A','B'],'ReviewRounds':[]}),))
    raw=b'%PDF-1.4\n% fixture only\n'
    c.execute('INSERT INTO documents(applicant_id,revision,kind,filename,mime,uploaded_utc,content) VALUES(?,?,?,?,?,?,?)',('A',1,'Học bạ','fixture.pdf','application/pdf','2026-01-01',raw))
    doc=c.execute('SELECT last_insert_rowid()').fetchone()[0]
    sql=re.search(r'"(INSERT INTO ocr_results\(document_id,page,text,tsv,read_utc\).*?)"',source).group(1)
    c.execute(sql,{'id':doc,'p':1,'x':'Mẫu OCR','s':'TSV','u':'2026-01-01'})
    c.commit();c.close()
    c=sqlite3.connect(db);c.execute('PRAGMA foreign_keys=ON')
    assert c.execute('SELECT content FROM documents WHERE id=? AND applicant_id=?',(doc,'A')).fetchone()[0]==raw
    assert c.execute('SELECT text FROM ocr_results WHERE document_id=? AND page=1',(doc,)).fetchone()[0]=='Mẫu OCR'
    assert json.loads(c.execute('SELECT snapshot FROM workspace').fetchone()[0])['Pending']==['A','B']
    c.execute(sql,{'id':doc,'p':1,'x':'Mẫu OCR mới','s':'TSV','u':'2026-01-02'})
    assert c.execute('SELECT count(*),text FROM ocr_results').fetchone()==(1,'Mẫu OCR mới')
    assert c.execute('UPDATE workspace SET version=version+1,snapshot=? WHERE id=1 AND version=?',('{}',0)).rowcount==0
    try:
        c.execute('INSERT INTO ocr_results VALUES(?,?,?,?,?)',(doc,31,'x','','now'))
        raise AssertionError('invalid page accepted')
    except sqlite3.IntegrityError: pass
    try:
        c.execute('INSERT INTO ocr_results VALUES(?,?,?,?,?)',(doc+999,1,'x','','now'))
        raise AssertionError('orphan accepted')
    except sqlite3.IntegrityError: pass
    c.commit();c.execute('DELETE FROM documents');assert c.execute('SELECT count(*) FROM ocr_results').fetchone()[0]==0
    c.rollback();assert c.execute('SELECT count(*) FROM documents').fetchone()[0]==1
    c.execute('DELETE FROM documents');c.execute('UPDATE workspace SET version=version+1,snapshot=? WHERE id=1 AND version=1',('{"Pending":[]}',));c.commit();c.close()
    c=sqlite3.connect(db);assert c.execute('SELECT count(*) FROM documents').fetchone()[0]==0;assert c.execute('SELECT count(*) FROM ocr_results').fetchone()[0]==0;assert c.execute('SELECT version FROM workspace').fetchone()[0]==2;assert c.execute('PRAGMA integrity_check').fetchone()[0]=='ok';c.close()
print('SQLite DDL/SQL via Python: restart, BLOB, OCR upsert, conflict guard, FK, CHECK, rollback, cascade, integrity: OK')
home=(root/'TuyenSinh.Web/Components/Pages/Home.razor').read_text()
for call in ['workspace.ResubmitEvidence(a.Id,supplementNote);Persist()', 'workspace.Archive(archiveId);Persist()', 'reviewNote);Persist()', 'workspace.SubmitRegistration(a,verification,registrationEditing);Persist()', 'else workspace.Add(a);Persist()', 'Store.Save(empty,storeVersion,reset:true)']:
    assert call in home,call
assert home.count('<DocumentArchive ')==2
assert 'ForeignKeys=true' in source and 'WHERE id=1 AND version=$v' in source
assert 'IPAddress.IsLoopback' in (root/'TuyenSinh.Web/Program.cs').read_text()
assert 'SnapshotJson()' in (root/'TuyenSinh.Core/AdmissionWorkspace.cs').read_text()
assert sum(p.read_text().count('[TestMethod]') for p in (root/'TuyenSinh.Tests').glob('*.cs'))>=76
print('V2.1 source guards: at least 76 MSTest methods present; baseline navigation retained; .NET not executed')
