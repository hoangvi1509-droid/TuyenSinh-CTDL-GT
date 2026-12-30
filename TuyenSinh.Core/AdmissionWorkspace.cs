using System.Text.Json;
namespace TuyenSinh.Core;

/// <summary>Phiên làm việc riêng, chỉ phục vụ mô phỏng. Không ra quyết định tuyển sinh thật.</summary>
public sealed class AdmissionWorkspace
{
    private readonly ApplicantList list = new(); private readonly IdIndex index = new();
    private readonly ReviewQueue queue = new(); private readonly AuditAvl audit = new();
    private long sequence;
    private readonly List<ReviewRound> rounds = new();
    // Trie tên được giữ suốt phiên và cập nhật khi thêm/sửa hồ sơ, không dựng lại mỗi lần tìm.
    // Mỗi tên được thêm dưới mọi hậu tố theo từ ("NGUYEN VAN AN", "VAN AN", "AN") để tìm được theo tên gọi.
    private NameTrie? names;
    // Bản sao đã sắp xếp dùng cho Binary Search, chỉ sắp lại khi dữ liệu đổi (sắp một lần, tra nhiều lần).
    private Applicant[]? byId, verifiedByTotal;
    private static List<string> NameKeys(string name)
    {
        var words = AdmissionScoring.SearchKey(name).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var keys = new List<string>();
        for (int i = 0; i < words.Length; i++) keys.Add(string.Join(" ", words, i, words.Length - i));
        return keys;
    }
    private void Insert(Applicant a)
    {
        index.Add(a.Id, list.Add(a));
        if(names is not null)foreach (var key in NameKeys(a.Name)) names.Add(key, a);
        byId = null; verifiedByTotal = null;
    }
    /// <summary>Duyệt lịch sử theo thứ tự ghi; trả bản sao để không sửa kết quả cũ.</summary>
    public List<ReviewRound> ReviewHistory(string? id = null)
    {
        string? key = id is null ? null : NormalizeId(id);
        var result = new List<ReviewRound>();
        foreach (var round in rounds) if (key is null || round.ApplicantId == key) result.Add(round.Copy());
        return result;
    }
    public List<AuditEntry> ApplicantTimeline(string id)
    {
        string key = NormalizeId(id); var result = new List<AuditEntry>();
        foreach (var entry in Logs()) if (entry.Id == key) result.Add(entry);
        return result;
    }
    private static string CleanNote(string? note, bool required = false)
    {
        string text = (note ?? "").Trim();
        if (text.Length > 500 || (required && text.Length == 0))
            throw new ArgumentException("Ghi chú tối đa 500 ký tự; bổ sung chứng từ phải ghi nội dung thay đổi.");
        return text;
    }
    private static string ChangedFields(Applicant old, Applicant next)
    {
        var fields = new List<string>();
        if (old.Name != next.Name) fields.Add("họ tên");
        if (old.Group != next.Group) fields.Add("nhóm");
        if (old.Score1 != next.Score1 || old.Score2 != next.Score2 || old.Score3 != next.Score3) fields.Add("điểm mẫu");
        if (old.Registration?.BirthDate != next.Registration?.BirthDate) fields.Add("ngày sinh");
        if (old.Registration?.School != next.Registration?.School) fields.Add("trường");
        if (old.Registration?.Phone != next.Registration?.Phone) fields.Add("điện thoại mẫu");
        if (old.Registration?.Priority != next.Registration?.Priority) fields.Add("ưu tiên");
        if (JsonSerializer.Serialize(old.Registration?.Form2026) != JsonSerializer.Serialize(next.Registration?.Form2026)) fields.Add("nội dung phiếu 2026");
        if (old.Registration is null && old.HasDocuments != next.HasDocuments) fields.Add("cờ giấy tờ mẫu");
        return fields.Count == 0 ? "không đổi trường khai báo" : string.Join(", ", fields);
    }
    public static string NormalizeId(string id) => id.Trim().ToUpperInvariant();
    // Không để bên gọi sửa mảng điểm, chứng từ hoặc kết quả trong workspace qua tham chiếu.
    private static Applicant CopyApplicant(Applicant a) => a with {
        Registration = a.Registration is null ? null : a.Registration with { Form2026 = a.Registration.Form2026?.Copy() },
        Evidence = a.Evidence is null ? null : a.Evidence with { Extended = a.Evidence.Extended?.Copy() },
        Check = a.Check is null ? null : new DocumentCheck((CheckItem[])a.Check.Items.Clone())
    };
    public Applicant? Find(string id) => index.Find(NormalizeId(id))?.Value is Applicant a ? CopyApplicant(a) : null;
    public List<Applicant> All() { var result=new List<Applicant>(); foreach(var a in list.Items())result.Add(CopyApplicant(a)); return result; }
    // Mã phiếu và định danh mẫu là hai khóa khác nhau. Quét tuyến tính để phát hiện
    // trùng căn cước, kể cả hồ sơ lưu trữ. Không dùng cấu trúc băm thư viện.
    private bool IdentityAvailable(Applicant proposed)
    {
        if(proposed.Registration?.Form2026 is not Exam2026 form)return true;
        string key=NormalizeId(form.Identity);
        foreach(var a in list.Items())
            if(a.Id!=proposed.Id && a.Registration?.Form2026 is Exam2026 other && NormalizeId(other.Identity)==key)return false;
        return true;
    }
    public string[] Pending() => queue.Snapshot();
    public List<AuditEntry> Logs(long from=1,long to=long.MaxValue) => audit.Range(from,to);
    private AuditEntry Log(string id,string action)
    { var entry=new AuditEntry(++sequence,DateTimeOffset.Now,id,action);audit.Add(entry);verifiedByTotal=null;return entry; }
    private static Applicant Validate(Applicant a)
    {
        string id=NormalizeId(a.Id), name=a.Name.Trim();
        if(id.Length is < 1 or > 24 || name.Length is < 1 or > 100) throw new ArgumentException("Mã dài 1–24, tên mẫu dài 1–100 ký tự.");
        foreach(char c in id) if(!((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c=='-' || c=='_')) throw new ArgumentException("Mã chỉ gồm chữ A–Z, số, dấu - và _.");
        if(a.Registration is not null) RegistrationRules.Validate(a.Registration);
        string group=a.Group;
        if(a.Registration?.Form2026 is Exam2026 f)
        {
            // Phiếu 2026: điểm, nhóm xếp hạng và trường lớp 12 luôn suy ra từ phiếu, không tin giá trị bên gọi gửi lên.
            var s=AdmissionScoring.SubjectScores(f);
            if(AdmissionScoring.Find(f.Combination) is AdmissionScoring.Combination c)group=c.Code;
            a=a with {Score1=s[0]??0,Score2=s[1]??0,Score3=s[2]??0,Registration=a.Registration with {School=f.Years[2].School,Form2026=f.Copy()}};
        }
        bool known=false;foreach(string g in Labels.Groups)if(g==group)known=true;foreach(string g in Labels.LegacyGroups)if(g==group)known=true;
        if(!known)throw new ArgumentException("Chọn tổ hợp xét tuyển hợp lệ.");
        if(a.Score1<0||a.Score1>10||a.Score2<0||a.Score2>10||a.Score3<0||a.Score3>10)throw new ArgumentException("Mỗi điểm phải từ 0 đến 10.");
        return a with { Id=id, Name=name, Group=group, Status=FileStatus.Pending, Evidence=null, Check=null, HasDocuments=a.Registration is null && a.HasDocuments };
    }
    public void SubmitRegistration(Applicant raw, DemoPhoneVerification verification, bool editing = false)
    {
        var d=raw.Registration ?? throw new ArgumentException("Thiếu phiếu đăng ký dự thi.");
        RegistrationRules.ValidateNew(d);
        var a=Validate(raw);
        if(editing){var existing=Find(a.Id)??throw new InvalidOperationException("Không tìm thấy hồ sơ.");if(existing.Status==FileStatus.Archived)throw new InvalidOperationException("Hồ sơ đã lưu trữ.");}
        else if(Find(a.Id) is not null)throw new InvalidOperationException("Mã hồ sơ đã tồn tại.");
        if(!IdentityAvailable(a))throw new InvalidOperationException("Căn cước mẫu đã thuộc một mã hồ sơ khác (kể cả hồ sơ lưu trữ).");
        verification.Consume(a.Id,d.Phone);
        if(editing) EditInternal(a); else AddInternal(a);
        Log(a.Id,"Xác thực hai bước mô phỏng thành công; nộp phiếu dự thi");
    }
    // Tương thích với dữ liệu mẫu V1.0; luồng đăng ký mới bắt buộc dùng SubmitRegistration.
    public void Add(Applicant raw)
    {
        if(raw.Registration is not null)throw new InvalidOperationException("Dùng phiếu đăng ký có xác thực.");
        AddInternal(raw);
    }
    private void AddInternal(Applicant raw)
    { var a=Validate(raw) with {Revision=1};if(index.Find(a.Id)is not null)throw new InvalidOperationException("Mã hồ sơ đã tồn tại.");Insert(a);queue.Enqueue(a.Id);Log(a.Id,"Tiếp nhận"); }
    public void Edit(Applicant raw)
    {
        if(raw.Registration is not null || Find(raw.Id)?.Registration is not null)throw new InvalidOperationException("Phiếu chi tiết phải xác thực lại khi sửa.");
        EditInternal(raw);
    }
    private void EditInternal(Applicant raw)
    {
        var a=Validate(raw);var node=index.Find(a.Id)??throw new InvalidOperationException("Không tìm thấy hồ sơ.");
        if(node.Value.Status==FileStatus.Archived)throw new InvalidOperationException("Không chỉnh sửa hồ sơ đã lưu trữ.");
        if(node.Value.Status!=FileStatus.Pending&&!Workflow.CanMove(node.Value.Status,FileStatus.Pending))throw new InvalidOperationException("Không thể chuyển trạng thái.");
        var previous = node.Value;
        string changed = ChangedFields(previous, a);
        node.Value=a with {Revision=checked(previous.Revision+1)};
        if(names is not null && previous.Name!=a.Name)
        {
            foreach(var key in NameKeys(previous.Name))names.Remove(key,previous.Id);
            foreach(var key in NameKeys(a.Name))names.Add(key,node.Value);
        }
        queue.Remove(a.Id);queue.Enqueue(a.Id);
        Log(a.Id,$"Nộp lại phiếu v{node.Value.Revision}; thay đổi: {changed}; từ {Labels.Status(previous.Status)} về cuối hàng chờ");
    }
    /// <summary>Bổ sung chứng từ, không sửa phiếu; chỉ hồ sơ cần bổ sung được xếp lại FIFO.
    /// Không tự công nhận chứng từ. Lần thẩm định sau phải đối chiếu lại đầy đủ.</summary>
    public void ResubmitEvidence(string id, string note)
    {
        var node = index.Find(NormalizeId(id)) ?? throw new InvalidOperationException("Không tìm thấy hồ sơ.");
        var a = node.Value;
        if (a.Status != FileStatus.NeedsCorrection || a.Registration is null)
            throw new InvalidOperationException("Chỉ phiếu chi tiết đang cần bổ sung được nộp lại chứng từ.");
        note = CleanNote(note, required: true);
        if (!Workflow.CanMove(a.Status, FileStatus.Pending)) throw new InvalidOperationException("Không thể chuyển trạng thái.");
        node.Value = a with { Status=FileStatus.Pending, Evidence=null, Check=null, HasDocuments=false };
        queue.Remove(a.Id); queue.Enqueue(a.Id);
        Log(a.Id, $"Bổ sung chứng từ (giữ phiếu v{a.Revision}); về cuối hàng chờ. Ghi chú: {note}");
    }
    /// <summary>Chỉ mở lại lần thẩm định cuối. Kết quả cũ vẫn nằm trong lịch sử.</summary>
    public void ReopenReview(string id,int revision,long sequence)
    {
        var node=index.Find(NormalizeId(id))??throw new InvalidOperationException("Không tìm thấy phiếu.");
        var a=node.Value;
        var last=rounds.FindLast(r=>r.ApplicantId==a.Id);
        if(a.Registration is null || a.Revision!=revision || last is null || last.Sequence!=sequence ||
           last.Outcome!=a.Status || last.Revision!=revision || !Workflow.CanMove(a.Status,FileStatus.Pending))
            throw new InvalidOperationException("Lần thẩm định đã thay đổi. Vui lòng tải lại.");
        node.Value=a with {Status=FileStatus.Pending,Check=null,Evidence=null,HasDocuments=false};
        queue.Enqueue(a.Id);
        Log(a.Id,$"Phúc tra lần #{sequence}, giữ phiếu v{revision} và đưa về cuối hàng chờ.");
    }
    public Applicant ReviewNext(ReviewDocuments? evidence = null, string? note = null)
        => ReviewAssigned(queue.Peek()??throw new InvalidOperationException("Hàng chờ đang rỗng."),evidence,note);

    /// <summary>Called by the web workflow only after it has validated the live assignment in its transaction.</summary>
    public Applicant ReviewAssigned(string id, ReviewDocuments? evidence = null, string? note = null)
    {
        string reviewNote=CleanNote(note);
        var node=index.Find(id)??throw new InvalidOperationException("Không tìm thấy hồ sơ.");
        var a=node.Value;
        if(a.Status!=FileStatus.Pending)throw new InvalidOperationException("Hồ sơ không còn chờ thẩm định.");
        DocumentCheck? check=null;
        if(a.Registration is not null)
        {
            if(evidence is null)throw new InvalidOperationException("Nhập dữ liệu đối chiếu trước khi kiểm tra phiếu chi tiết.");
            evidence.Extended?.ValidateShape();
            check=DocumentVerifier.Compare(a,evidence);
        }
        FileStatus next=(check?.Passed ?? a.HasDocuments)?FileStatus.Verified:FileStatus.NeedsCorrection;
        if(!Workflow.CanMove(a.Status,next))throw new InvalidOperationException("Trạng thái không phù hợp.");
        // Chuẩn bị bản chụp trước khi thay đổi hàng đợi.
        ReviewDocuments? stored = check is null || evidence is null ? null : (evidence with {Extended=evidence.Extended?.Copy()});
        CheckItem[] items = check is null ? [new("Giấy tờ mẫu V1.0", "Đầy đủ", a.HasDocuments ? "Đủ" : "Thiếu", a.HasDocuments)] : (CheckItem[])check.Items.Clone();
        if(queue.Peek()==id)queue.Dequeue();else queue.Remove(id);
        node.Value=a with { Status=next, Evidence=stored, Check=check, HasDocuments=check?.Passed ?? a.HasDocuments };
        var entry=Log(id,$"Thẩm định phiếu v{a.Revision}: {Labels.Status(next)}");
        rounds.Add(new(entry.Sequence,entry.Time,id,a.Revision,next,reviewNote,items));
        return CopyApplicant(node.Value);
    }
    public void Archive(string id)
    {
        var node=index.Find(NormalizeId(id))??throw new InvalidOperationException("Không tìm thấy hồ sơ.");
        if(!Workflow.CanMove(node.Value.Status,FileStatus.Archived))throw new InvalidOperationException("Hồ sơ đã lưu trữ.");
        node.Value=node.Value with { Status=FileStatus.Archived };queue.Remove(node.Value.Id);Log(node.Value.Id,"Lưu trữ hồ sơ");
    }
    /// <summary>Tìm theo tiền tố của họ tên hoặc của tên gọi, không phân biệt dấu và hoa/thường.
    /// Trie trả về mã; trạng thái mới nhất luôn lấy lại qua bảng băm. Mã trùng (một tên khớp ở nhiều hậu tố)
    /// được loại sau khi Merge Sort theo mã.</summary>
    public List<Applicant> SearchPrefix(string query)
    {
        string key=AdmissionScoring.SearchKey(query);
        if(key.Length==0)return All();
        if(names is null)
        {
            names=new();
            foreach(var file in list.Items())foreach(var part in NameKeys(file.Name))names.Add(part,file);
        }
        var found=new List<Applicant>();
        foreach(var hit in names.Prefix(key))if(index.Find(hit.Id)?.Value is Applicant current)found.Add(current);
        var sorted=ApplicantAlgorithms.MergeSort(found,ApplicantAlgorithms.CompareId);
        var result=new List<Applicant>();
        for(int i=0;i<sorted.Length;i++)if(i==0||sorted[i].Id!=sorted[i-1].Id)result.Add(CopyApplicant(sorted[i]));
        return result;
    }
    /// <summary>Binary Search trên mảng mã đã sắp. Mảng chỉ sắp lại khi có hồ sơ mới (mã không đổi khi sửa).</summary>
    public Applicant? FindBinary(string id)
    {
        byId??=ApplicantAlgorithms.MergeSort(list.Items(),ApplicantAlgorithms.CompareId);
        return ApplicantAlgorithms.BinarySearch(byId,NormalizeId(id)) is Applicant hit && index.Find(hit.Id)?.Value is Applicant current ? CopyApplicant(current) : null;
    }
    public List<RankedApplicant> Rank(string group,int quota)
    {
        if(quota<0||quota>10000)throw new ArgumentException("Chỉ tiêu mô phỏng từ 0 đến 10.000.");
        bool all=group==Labels.AllGroups;
        var heap=new ScoreHeap();foreach(var a in list.Items())if(a.Status==FileStatus.Verified&&a.HasRankingScores&&(all||a.Group==group))heap.Push(a);
        var result=new List<RankedApplicant>();int rank=0;while(heap.Pop() is Applicant a){rank++;result.Add(new(rank,CopyApplicant(a),rank<=quota));}return result;
    }
    /// <summary>Đếm hồ sơ đã kiểm tra có điểm xét tuyển trong [min,max]: hai lần Binary Search tìm biên trên
    /// mảng đã sắp theo điểm. Mảng chỉ sắp lại sau khi có thao tác ghi (mỗi thao tác đều ghi nhật ký).</summary>
    public int CountRange(decimal min,decimal max)
    {
        if(verifiedByTotal is null){var verified=new List<Applicant>();foreach(var a in list.Items())if(a.Status==FileStatus.Verified&&a.HasRankingScores)verified.Add(a);verifiedByTotal=ApplicantAlgorithms.MergeSort(verified,(a,b)=>a.Total.CompareTo(b.Total));}
        return ApplicantAlgorithms.CountRange(verifiedByTotal,min,max);
    }
    public string ExportJson()=>JsonSerializer.Serialize(new { Note="Dữ liệu mô phỏng, không phải hồ sơ tuyển sinh thật", Applicants=All(), Pending=Pending(), Audit=Logs(), ReviewRounds=ReviewHistory() },new JsonSerializerOptions{WriteIndented=true});
    public bool CheckInvariant()
    {
        // Reuse the project's chained hash table instead of rescanning the queue and all identities per file.
        var waiting=Pending();int n=0;
        var queued=new IdIndex();var identities=new IdIndex();
        foreach(string id in waiting)
        {
            var node=index.Find(id);
            if(node is null || node.Value.Status!=FileStatus.Pending || queued.Find(id) is not null)return false;
            queued.Add(id,node);
        }
        foreach(var a in list.Items())
        {
            var node=index.Find(a.Id);
            if(node is null || !ReferenceEquals(node.Value,a))return false;
            if(a.Registration?.Form2026 is Exam2026 f)
            {
                var key=NormalizeId(f.Identity);
                if(identities.Find(key) is not null)return false;
                identities.Add(key,node);
            }
            if(a.Status==FileStatus.Pending && (a.Check is not null || a.Evidence is not null))return false;
            ReviewRound? latest=null;
            if(a.Check is not null || a.Status is FileStatus.Verified or FileStatus.NeedsCorrection)
                latest=rounds.FindLast(r=>r.ApplicantId==a.Id && r.Revision==a.Revision);
            if(a.Registration is not null)
            {
                if(a.Status is FileStatus.Verified or FileStatus.NeedsCorrection)
                    if(a.Check is null || a.Evidence is null || a.Check.Passed!=(a.Status==FileStatus.Verified) || a.HasDocuments!=a.Check.Passed)return false;
                if(a.Check is not null)
                {
                    if(a.Evidence is null || latest is null || latest.Items.Length!=a.Check.Items.Length || latest.Outcome!=(a.Check.Passed?FileStatus.Verified:FileStatus.NeedsCorrection))return false;
                    try
                    {
                        a.Evidence.Extended?.ValidateShape();
                        var recomputed=DocumentVerifier.Compare(a,a.Evidence);
                        if(recomputed.Items.Length!=a.Check.Items.Length)return false;
                        for(int i=0;i<a.Check.Items.Length;i++)
                        {
                            // So kết quả và tên trường, không phụ thuộc định dạng số theo locale.
                            if(a.Check.Items[i]!=latest.Items[i] || recomputed.Items[i].Field!=a.Check.Items[i].Field || recomputed.Items[i].Matches!=a.Check.Items[i].Matches)return false;
                        }
                    }
                    catch(ArgumentException){return false;}
                }
                else if(a.Evidence is not null)return false;
            }
            else if(a.Check is not null || a.Evidence is not null)return false;
            if(a.Status is FileStatus.Verified or FileStatus.NeedsCorrection)
                if(latest is null || latest.Outcome!=a.Status || a.HasDocuments!=(a.Status==FileStatus.Verified))return false;
            if(a.Status==FileStatus.Pending){n++;if(queued.Find(a.Id) is null)return false;}
        }
        long previousSequence=0;
        foreach(var round in rounds)
        {
            var a=index.Find(round.ApplicantId)?.Value;
            if(a is null || round.Sequence<=previousSequence || round.Revision<1 || round.Revision>a.Revision || round.Items.Length==0) return false;
            if(round.Outcome!=(round.IssueCount==0?FileStatus.Verified:FileStatus.NeedsCorrection)) return false;
            var entry=audit.Find(round.Sequence);
            if(entry is null || entry.Id!=round.ApplicantId || entry.Time!=round.Time) return false;
            previousSequence=round.Sequence;
        }
        return n==waiting.Length&&audit.IsBalanced();
    }
    /// <summary>Chụp dữ liệu để lưu SQLite. Khi nạp, tự dựng lại các CTDL thay vì dùng SQL thay thế giải thuật.</summary>
    public string SnapshotJson() => JsonSerializer.Serialize(new WorkspaceSnapshot(1, All(), Pending(), Logs(), ReviewHistory()));
    public static AdmissionWorkspace Restore(string json)
    {
        var snapshot = JsonSerializer.Deserialize<WorkspaceSnapshot>(json) ?? throw new InvalidDataException("Bản chụp rỗng.");
        if (snapshot.SchemaVersion != 1 || snapshot.Applicants is null || snapshot.Pending is null || snapshot.Audit is null || snapshot.ReviewRounds is null)
            throw new InvalidDataException("Phiên bản hoặc cấu trúc bản chụp không hợp lệ.");
        var ws = new AdmissionWorkspace();
        var seenIdentities=new IdIndex();
        foreach (var a in snapshot.Applicants)
        {
            var validated = Validate(a);
            if (validated.Id != a.Id || validated.Name != a.Name || a.Revision < 1 || !Enum.IsDefined(a.Status) || ws.index.Find(a.Id) is not null)
                throw new InvalidDataException("Hồ sơ lưu không hợp lệ hoặc trùng mã.");
            // Keep the saved status, audit and revision. Derive the current combination from the form.
            ws.Insert(a with { Group=validated.Group, Score1=validated.Score1, Score2=validated.Score2, Score3=validated.Score3 });
            if(a.Registration?.Form2026 is Exam2026 f)
            {
                string key=NormalizeId(f.Identity);
                if(seenIdentities.Find(key) is not null)throw new InvalidDataException("Kho cũ có căn cước mẫu trùng giữa các hồ sơ; sao lưu và rà soát trước khi dùng.");
                seenIdentities.Add(key,ws.index.Find(a.Id)!);
            }
        }
        foreach (string id in snapshot.Pending)
        {
            if (ws.Find(id)?.Status != FileStatus.Pending || NormalizeId(id) != id) throw new InvalidDataException("Mã hàng đợi không hợp lệ.");
            ws.queue.Enqueue(id);
        }
        foreach (var entry in snapshot.Audit)
        {
            if (entry.Sequence <= ws.sequence || ws.Find(entry.Id) is null) throw new InvalidDataException("Nhật ký không hợp lệ.");
            ws.audit.Add(entry); ws.sequence = entry.Sequence;
        }
        foreach (var round in snapshot.ReviewRounds) { if(round is null || round.Items is null || round.Items.Length==0)throw new InvalidDataException("Lịch sử thẩm định thiếu nội dung."); ws.rounds.Add(round.Copy()); }
        if (!ws.CheckInvariant()) throw new InvalidDataException("Bản chụp vi phạm bất biến nghiệp vụ.");
        return ws;
    }
    public static AdmissionWorkspace Sample(int seed=42)
    {
        var ws=new AdmissionWorkspace();var random=new Random(seed);
        for(int i=1;i<=36;i++)ws.Add(new($"HS{i:000}",$"Thí sinh mẫu {i:000}",Labels.Groups[(i-1)%3],random.Next(40,101)/10m,random.Next(40,101)/10m,random.Next(40,101)/10m,i%5!=0));
        for(int i=0;i<18;i++)ws.ReviewNext();return ws;
    }
}
