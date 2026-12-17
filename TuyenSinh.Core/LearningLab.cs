namespace TuyenSinh.Core;

// Các ảnh trạng thái chỉ chứa bản sao nhãn của dữ liệu giả lập.
public sealed record LabCell(string Label, string Detail = "", bool Active = false);
public sealed record LabTreeNode(string Label, string Detail, LabTreeNode[] Children);
public sealed record LabFrame(string Title, string Explanation, LabCell[] Cells, LabTreeNode? Tree = null);
public sealed record LabRun(LabFrame[] Frames, string Result);
public sealed record LabTopic(string Id, string Name, string Owner, string Source, string Concept,
    string Complexity, string Application, string DefaultInput, string InputHelp, string Question, string Answer);

/// <summary>Phòng học độc lập. Không nhận workspace, tài khoản, database hay hồ sơ thật.</summary>
public static class LearningLab
{
    public static readonly LabTopic[] Topics =
    [
        new("list", "Danh sách liên kết đơn", "Trần Hồng Duy", "Structures.cs · ApplicantList.Add / Items", "Mỗi nút chứa hồ sơ và liên kết Next tới nút sau. Head là đầu, tail là cuối.", "Thêm cuối O(1); tìm theo duyệt O(n); bộ nhớ O(n).", "Giữ thứ tự tiếp nhận. Bảng băm trỏ tới nút để tra cứu nhanh.", "12, 7, 25, 9, 31", "1–10 mã số khác nhau từ 0 đến 99.", "Vì sao thêm cuối không cần duyệt?", "Có tail; nối tail.Next với nút mới rồi cập nhật tail."),
        new("queue", "Circular Queue", "Nguyễn Ngọc Thành Thắng", "Structures.cs · ReviewQueue.Enqueue / Dequeue", "FIFO: người vào trước được lấy trước. Chỉ số vật lý quay vòng bằng phép chia dư.", "Enqueue O(1) khấu hao (mở rộng O(n)); Dequeue O(1); Remove O(n); bộ nhớ O(n).", "Hồ sơ bổ sung hợp lệ được xếp lại cuối hàng thẩm định.", "1, 2, 3, 4, 5, 6", "1–10 mã số khác nhau từ 0 đến 99. Demo dùng dung lượng đầu 4, nghiệp vụ dùng 16.", "Vì sao head không luôn ở ô 0?", "Dequeue tăng head theo modulo dung lượng, không dồn toàn bộ mảng."),
        new("hash", "Hash Table móc xích", "Lò Khánh Toàn", "Structures.cs · IdIndex.Add / Find", "Hàm băm chọn một bucket; các khóa va chạm được giữ bằng danh sách móc xích.", "Tra cứu trung bình O(1) theo số hồ sơ nếu phân bố tốt, xấu nhất O(n); cộng chi phí băm/so sánh chuỗi. Bộ nhớ O(n + m), m là số bucket.", "Tra mã hồ sơ, chống trùng; va chạm băm không đồng nghĩa trùng mã.", "", "Tự tìm hai mã mẫu cùng bucket trong bảng 127 ô.", "Hai mã cùng bucket có phải là một hồ sơ?", "Không. Phải so sánh toàn bộ khóa; hai khóa khác nhau vẫn có thể cùng bucket."),
        new("trie", "Trie tìm tiền tố", "Nguyễn Mai Thành", "Structures.cs · NameTrie.Add / Prefix", "Mỗi cạnh biểu diễn một ký tự. Tên có tiền tố chung chia sẻ nhánh.", "Đi qua L ký tự O(L·d), d là số cạnh con tối đa do duyệt List; thu kết quả thêm O(s + k) với s nút nhánh, k hồ sơ. Bộ nhớ theo số nút và giá trị.", "Tìm theo tiền tố họ tên đã chuẩn hóa Unicode, không bỏ dấu tiếng Việt.", "AN", "Nhập tiền tố tối đa 20 ký tự; bộ mẫu AN, ANH, AN NA, BẢO, BÌNH.", "Vì sao tìm 'AN' có thể ra 'ANH'?", "Đi đến nút AN rồi thu tất cả hồ sơ kết thúc tại nút hoặc hậu duệ."),
        new("merge", "Merge Sort", "Vi Văn Quyến", "Algorithms.cs · ApplicantAlgorithms.MergeSort", "Chia mảng làm hai, sắp xếp từng nửa, sau đó trộn hai nửa đã có thứ tự.", "Thời gian O(n log n); bộ nhớ phụ O(n) (và ngăn xếp O(log n)).", "Sắp xếp bản sao hồ sơ theo điểm giảm dần; cùng điểm thì mã tăng dần. Không đổi thứ tự tiếp nhận.", "21, 14, 28, 21, 17, 25", "1–10 tổng điểm nguyên từ 0 đến 30; cho phép trùng điểm.", "Merge Sort ổn định nghĩa là gì?", "Các phần tử bằng nhau theo bộ so sánh giữ thứ tự tương đối; cùng điểm nhưng khác mã vẫn được phân thứ tự theo mã."),
        new("binary", "Binary Search", "Phạm Trúc Linh", "Algorithms.cs · ApplicantAlgorithms.BinarySearch / CountRange", "So sánh khóa đích với phần tử giữa, rồi loại bỏ một nửa không thể chứa khóa.", "Tìm O(log n) trên mảng đã sắp; bộ nhớ phụ O(1). Chuẩn bị mảng bằng Merge Sort tốn O(n log n).", "Tìm mã chính xác; hai lần tìm biên cho truy vấn khoảng điểm.", "19, 3, 27, 8, 12, 35", "1–10 mã số khác nhau 0–99. Chọn mã cần tìm riêng.", "Có được áp dụng trực tiếp cho mảng chưa sắp?", "Không. Quy tắc loại một nửa dựa trên thứ tự tăng dần của khóa."),
        new("heap", "Max-Heap", "Lê Nguyễn Diệu Lan", "Algorithms.cs · ScoreHeap.Push / Pop", "Cây nhị phân hoàn chỉnh lưu trong mảng; cha không kém con theo bộ so sánh.", "Push O(log n) khấu hao; Pop O(log n); xem gốc O(1); bộ nhớ O(n).", "Lấy hồ sơ điểm cao nhất, hòa điểm lấy mã nhỏ hơn. Heap không phải mảng đã sắp toàn bộ.", "20, 28, 18, 28, 24", "1–10 tổng điểm nguyên từ 0 đến 30; cho phép trùng điểm.", "Heap có sắp xếp hoàn toàn các phần tử không?", "Không. Chỉ đảm bảo quan hệ cha–con; muốn lấy thứ tự đầy đủ phải Pop nhiều lần."),
        new("topk", "Top K theo chỉ tiêu", "Hoàng Tiến Dũng", "AdmissionWorkspace.cs · Rank; Algorithms.cs · ScoreHeap", "Đưa ứng viên đủ điều kiện vào Max-Heap; lấy K hồ sơ tốt nhất theo thứ tự.", "Với n ứng viên hợp lệ, m=min(K,n), riêng lấy top K bằng heap Push từng phần tử: O(n log n + m log n), bộ nhớ O(n). Rank hiện tại lấy hết n hạng O(n log n), rồi đánh dấu top K.", "Minh họa phân bổ chỉ tiêu cho một nhóm, không phải kết quả trúng tuyển.", "22, 27, 19, 27, 25, 20", "1–10 tổng điểm nguyên 0–30; tất cả hồ sơ demo đã kiểm tra, cùng nhóm. Chọn K.", "Nếu chỉ tiêu 0 hoặc lớn hơn số hồ sơ?", "Top K rỗng nếu K=0; nếu K≥n thì tối đa n hồ sơ, không tạo hồ sơ giả."),
        new("avl", "AVL Tree", "Lâm Gia Huy", "Structures.cs · AuditAvl.Add / Find / Range", "Cây tìm kiếm nhị phân tự cân bằng. b = chiều cao trái − chiều cao phải; |b| ≤ 1 sau khi chèn.", "Chèn/tìm O(log n); truy vấn khoảng O(log n + k) với k bản ghi trả về; bộ nhớ O(n).", "Lưu nhật ký bằng Sequence duy nhất, không mất bản ghi có thời gian trùng.", "30, 10, 20, 40, 50, 5", "1–10 khóa nhật ký khác nhau từ 0 đến 99. Thử 30,20,10 (LL), 10,20,30 (RR), 30,10,20 (LR), 10,30,20 (RL).", "Tại sao AVL cần xoay?", "Để giảm lệch chiều cao và giữ thứ tự BST; nhờ đó tìm kiếm không suy biến thành danh sách."),
        new("bfs", "Graph và BFS", "Đỗ Hùng Phong", "Algorithms.cs · Workflow.CanMove / Path", "Đỉnh là trạng thái, cạnh là chuyển trạng thái hợp lệ. BFS dùng FIFO, đánh dấu đỉnh đã phát hiện và lưu đỉnh trước.", "Triển khai thực tế duyệt ma trận kề: O(V²) thời gian (xấu nhất), O(V) bộ nhớ phụ ngoài ma trận O(V²). Danh sách kề mới cho O(V+E).", "Tìm đường chuyển trạng thái, không trực tiếp thực hiện hoặc cấp quyền chuyển trạng thái.", "", "Chọn trạng thái bắt đầu và đích, xem ma trận kề và hàng đợi.", "BFS tìm đường ngắn nhất theo gì?", "Theo số cạnh trong đồ thị không trọng số, không phải thời gian xử lý hồ sơ.")
    ];

    public static LabRun Run(string topic, string input, int target = 12, int quota = 3,
        FileStatus from = FileStatus.NeedsCorrection, FileStatus to = FileStatus.Verified)
    {
        if (input.Length > 120) throw new ArgumentException("Dữ liệu mẫu quá dài.");
        return topic switch
        {
            "list" => ListDemo(Parse(input, 99, true)),
            "queue" => QueueDemo(Parse(input, 99, true)),
            "hash" => HashDemo(),
            "trie" => TrieDemo(input),
            "merge" => MergeDemo(Parse(input, 30, false)),
            "binary" => BinaryDemo(Parse(input, 99, true), target),
            "heap" => HeapDemo(Parse(input, 30, false), null),
            "topk" => HeapDemo(Parse(input, 30, false), quota),
            "avl" => AvlDemo(Parse(input, 99, true)),
            "bfs" => BfsDemo(from, to),
            _ => throw new ArgumentException("Chủ đề không tồn tại.")
        };
    }
    private static int[] Parse(string input, int max, bool unique)
    {
        string[] parts = input.Split([',', ';', ' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 1 || parts.Length > 10) throw new ArgumentException("Nhập từ 1 đến 10 số nguyên, cách nhau bằng dấu phẩy hoặc khoảng trắng.");
        int[] values = new int[parts.Length];
        for (int i=0; i<parts.Length; i++)
        {
            if (!int.TryParse(parts[i], out int v) || v<0 || v>max) throw new ArgumentException($"Mỗi số phải từ 0 đến {max}.");
            if (unique) for(int j=0;j<i;j++) if(values[j]==v) throw new ArgumentException("Khóa/mã trong bài này phải khác nhau.");
            values[i]=v;
        }
        return values;
    }
    private static string Id(int value) => $"HS{value:D2}";
    private static Applicant Sample(string id, int score=0, string name="Thí sinh mẫu")
    {
        int a=Math.Min(10,score),b=Math.Min(10,score-a);
        return new Applicant(id,name,"Nhóm A",a,b,score-a-b,true,FileStatus.Verified);
    }
    private static Applicant[] Scores(int[] values)
    {
        var a=new Applicant[values.Length];for(int i=0;i<a.Length;i++)a[i]=Sample(Id(i+1),values[i]);return a;
    }
    private static LabCell[] ScoreCells(Applicant[] data, int lo=-1, int hi=-1)
    {
        var cells=new LabCell[data.Length];for(int i=0;i<data.Length;i++)cells[i]=new LabCell(data[i].Total.ToString("0"),$"[{i}] {data[i].Id}",i>=lo&&i<hi);return cells;
    }
    private static string ScoreOrder(IEnumerable<Applicant> data)
    {
        var parts=new List<string>();foreach(var a in data)parts.Add($"{a.Id}: {a.Total:0}");return string.Join(" → ",parts);
    }
    private static LabRun ListDemo(int[] values)
    {
        var list=new ApplicantList();var frames=new List<LabFrame>();
        LabCell[] View(string active="")
        {
            var ids=new List<string>();foreach(var a in list.Items())ids.Add(a.Id);
            var cells=new LabCell[ids.Count];for(int i=0;i<ids.Count;i++)cells[i]=new LabCell(ids[i],$"{(i==0?"head · ":"")}{(i==ids.Count-1?"tail · Next=null":"Next="+ids[i+1])}",ids[i]==active);return cells;
        }
        frames.Add(new("Khởi tạo", "head = tail = null.", []));
        foreach(int v in values){string id=Id(v);list.Add(Sample(id));frames.Add(new($"Thêm {id}","Nối nút mới vào cuối và cập nhật tail; head không đổi nếu danh sách đã có nút.",View(id)));}
        string target=Id(values[^1]);int examined=0;
        foreach(var a in list.Items()){examined++;frames.Add(new($"Duyệt {a.Id}",a.Id==target?"Đã gặp mã cần tìm.":"Chưa khớp, theo Next sang nút tiếp.",View(a.Id)));if(a.Id==target)break;}
        return new(frames.ToArray(),$"Tìm {target} sau {examined} lượt duyệt; thứ tự liên kết được giữ nguyên.");
    }
    private static LabRun QueueDemo(int[] values)
    {
        var q=new ReviewQueue(4);var frames=new List<LabFrame>();var removed=new List<string>();
        void Save(string title,string explanation)
        {
            var state=q.LabState();int tail=(state.Head+state.Count)%state.Slots.Length;
            var cells=new LabCell[state.Slots.Length];for(int i=0;i<cells.Length;i++)cells[i]=new LabCell(string.IsNullOrEmpty(state.Slots[i])?"—":state.Slots[i],$"[{i}]{(i==state.Head?" head":"")}{(i==tail?" next":"")}",i==state.Head&&state.Count>0);
            frames.Add(new(title,$"{explanation} head={state.Head}, ô thêm kế tiếp={tail} (nếu chưa đầy), count={state.Count}/{cells.Length}. FIFO: {string.Join(" → ",q.Snapshot())}",cells));
        }
        Save("Khởi tạo","Mảng vòng 4 ô (chỉ dùng cho demo).");
        for(int i=0;i<values.Length;i++)
        {
            if(i==3){var popped=q.Dequeue()!;removed.Add(popped);Save($"Dequeue {popped}","Lấy đầu hàng để minh họa ô trống và vòng lại.");}
            int old=q.LabState().Slots.Length;string id=Id(values[i]);q.Enqueue(id);Save($"Enqueue {id}",q.LabState().Slots.Length>old?"Mảng đầy: mở rộng, sao chép theo thứ tự FIFO rồi thêm.":"Thêm ở (head + count cũ) mod dung lượng.");
        }
        while(q.Count>0){var popped=q.Dequeue()!;removed.Add(popped);Save($"Dequeue {popped}","Xóa ô đầu và tăng head theo modulo, không dồn mảng.");}
        return new(frames.ToArray(),$"Thứ tự lấy ra: {string.Join(" → ",removed)}. FIFO được bảo toàn.");
    }
    private static LabRun HashDemo()
    {
        var list=new ApplicantList();var index=new IdIndex();var frames=new List<LabFrame>();string first="HS001",second="",other="";
        int bucket=index.LabBucket(first);
        for(int i=2;i<=999;i++){string id=$"HS{i:D3}";int b=index.LabBucket(id);if(b==bucket&&second=="")second=id;if(b!=bucket&&other=="")other=id;if(second!=""&&other!="")break;}
        if(second==""||other=="")throw new InvalidOperationException("Không tìm được mẫu va chạm.");
        frames.Add(new("Bảng rỗng","127 bucket. Chỉ vẽ các ô có dữ liệu; hàm băm chọn vị trí từ mã.",[]));
        foreach(string id in new[]{first,second,other}){index.Add(id,list.Add(Sample(id)));frames.Add(new($"Thêm {id} vào ô {index.LabBucket(id)}",id==second?"Va chạm: chèn đầu chuỗi của bucket, không ghi đè khóa cũ.":"Khóa mới được lưu trong bucket do hàm băm tính.",index.LabBuckets()));}
        var match=index.FindTraced(first,(key,ok)=>frames.Add(new($"So sánh khóa {key}",ok?"Khớp toàn bộ khóa.":"Cùng bucket nhưng khác mã, tiếp tục theo Next.",index.LabBuckets())));
        if(match is null)throw new InvalidOperationException("Không tìm được mã đã thêm.");
        bool rejected=false;try{index.Add(first,match);}catch(InvalidOperationException){rejected=true;}
        frames.Add(new("Thử thêm mã trùng",rejected?"IdIndex từ chối khóa đã tồn tại; không thêm vào danh sách hồ sơ.":"Lỗi: khóa trùng không bị từ chối.",index.LabBuckets()));
        return new(frames.ToArray(),$"{first} và {second} cùng ô {bucket}; tra cứu {first} thành công; trùng mã {(rejected?"bị từ chối":"không bị từ chối")}.");
    }
    private static LabRun TrieDemo(string query)
    {
        if(query.Length>20)throw new ArgumentException("Tiền tố tối đa 20 ký tự.");
        var trie=new NameTrie();var frames=new List<LabFrame>();string[] names=["AN","ANH","AN NA","BẢO","BÌNH"];
        frames.Add(new("Trie rỗng","Bắt đầu từ nút gốc.",[],trie.LabTree()));
        for(int i=0;i<names.Length;i++){trie.Add(Sample(Id(i+1),name:names[i]));frames.Add(new($"Thêm {names[i]}","Dùng lại cạnh ký tự nếu đã tồn tại; lưu mã hồ sơ tại nút kết thúc.",[],trie.LabTree()));}
        string traversed="";var matches=trie.PrefixTraced(query,(ch,ok)=>{traversed+=ch;frames.Add(new($"Duyệt tiền tố '{traversed}'",ok?"Có cạnh tương ứng, đi tiếp.":"Không có cạnh tương ứng, kết quả rỗng.",[],trie.LabTree()));});
        var cells=new List<LabCell>();foreach(var a in matches)cells.Add(new(a.Name,a.Id,true));
        frames.Add(new("Thu kết quả",$"Có {matches.Count} hồ sơ khớp tiền tố '{NameTrie.Normalize(query)}'.",cells.ToArray(),trie.LabTree()));
        return new(frames.ToArray(),$"{matches.Count} hồ sơ khớp tiền tố.");
    }
    private static LabRun MergeDemo(int[] values)
    {
        var a=Scores(values);var frames=new List<LabFrame>{new("Mảng ban đầu","Các tổng điểm mẫu; mỗi phần tử có một mã riêng.",ScoreCells(a))};
        var sorted=ApplicantAlgorithms.MergeSortTraced(a,ApplicantAlgorithms.CompareScore,(title,data,lo,hi)=>frames.Add(new(title,$"Đoạn xử lý [{lo},{hi}) (cận phải không gồm). Chỉ các ô tô màu thuộc đoạn này.",ScoreCells(data,lo,hi))));
        frames.Add(new("Kết quả","Điểm giảm dần, bằng điểm thì mã tăng dần. Mảng đầu vào không bị sửa.",ScoreCells(sorted,0,sorted.Length)));
        return new(frames.ToArray(),ScoreOrder(sorted));
    }
    private static LabRun BinaryDemo(int[] values,int target)
    {
        if(target<0||target>99)throw new ArgumentException("Mã cần tìm từ 0 đến 99.");
        var a=new List<Applicant>();foreach(int v in values)a.Add(Sample(Id(v)));
        var sorted=ApplicantAlgorithms.MergeSort(a,ApplicantAlgorithms.CompareId);var frames=new List<LabFrame>();
        LabCell[] View(int lo=-1,int mid=-1,int hi=-1){var cells=new LabCell[sorted.Length];for(int i=0;i<cells.Length;i++)cells[i]=new(sorted[i].Id,$"[{i}] {(i==mid?"mid":i>=lo&&i<=hi?"đang xét":"ngoài khoảng")}",i==mid);return cells;}
        frames.Add(new("Chuẩn bị mảng tăng dần",$"Dùng Merge Sort theo mã. Tìm {Id(target)}.",View(0,-1,sorted.Length-1)));
        var found=ApplicantAlgorithms.BinarySearchTraced(sorted,Id(target),(lo,mid,hi,c)=>frames.Add(new($"lo={lo}, mid={mid}, hi={hi}",c==0?"Khóa giữa trùng khóa cần tìm.":c<0?"Khóa giữa nhỏ hơn đích: lo = mid + 1.":"Khóa giữa lớn hơn đích: hi = mid − 1.",View(lo,mid,hi))));
        string result=found is null?$"Không tìm thấy {Id(target)}.":$"Tìm thấy {found.Id}.";
        int foundIndex=-1; if(found is not null)for(int i=0;i<sorted.Length;i++)if(sorted[i].Id==found.Id){foundIndex=i;break;}
        frames.Add(new("Kết quả",result,View(foundIndex,foundIndex,foundIndex)));return new(frames.ToArray(),result);
    }
    private static LabTreeNode? HeapTree(Applicant[] data,int i=0,string position="Gốc")
    {
        if(i>=data.Length)return null;var children=new List<LabTreeNode>();var l=HeapTree(data,2*i+1,"Trái");var r=HeapTree(data,2*i+2,"Phải");if(l is not null)children.Add(l);if(r is not null)children.Add(r);
        return new(data[i].Total.ToString("0"),$"{data[i].Id} · {position} · [{i}]",children.ToArray());
    }
    private static LabRun HeapDemo(int[] values,int? quota)
    {
        if(quota is <0 or >10000)throw new ArgumentException("Chỉ tiêu mẫu từ 0 đến 10.000.");
        var heap=new ScoreHeap();var frames=new List<LabFrame>();var removed=new List<Applicant>();Applicant[] last=[];
        frames.Add(new("Heap rỗng","Điểm cao hơn đứng trước; cùng điểm thì mã nhỏ hơn.",[]));
        void Capture(string title,Applicant[] a){last=a;frames.Add(new(title,"Ảnh mảng heap trong lúc thực hiện; có thể tạm vi phạm quan hệ cha–con trước khi vun xong.",ScoreCells(a),HeapTree(a)));}
        foreach(var a in Scores(values)){heap.PushTraced(a,(title,data)=>Capture($"Push {a.Id}: {title}",data));frames.Add(new("Hoàn tất Push","Quan hệ cha–con đã được khôi phục.",ScoreCells(last),HeapTree(last)));}
        // Top K demo dừng sau K; Rank nghiệp vụ lấy hết n rồi đánh dấu top K.
        int take=quota.HasValue?Math.Min(quota.Value,heap.Count):heap.Count;
        for(int i=0;i<take;i++){var best=heap.PopTraced(Capture)!;removed.Add(best);frames.Add(new($"Đã lấy hạng {i+1}",$"{best.Id}: {best.Total:0} điểm. Đã lấy: {ScoreOrder(removed)}",ScoreCells(last),HeapTree(last)));}
        string result=removed.Count==0?"Không lấy hồ sơ (K=0).":ScoreOrder(removed);
        frames.Add(new("Kết quả",quota.HasValue?$"Top {take} trong {values.Length} hồ sơ giả lập. {result}":$"Thứ tự Pop: {result}",ScoreCells(removed.ToArray())));
        return new(frames.ToArray(),result);
    }
    private static LabRun AvlDemo(int[] values)
    {
        var tree=new AuditAvl();var frames=new List<LabFrame>{new("Cây rỗng","Mỗi khóa Sequence là duy nhất.",[])};
        foreach(int key in values){var rotations=new List<string>();tree.AddTraced(new AuditEntry(key,DateTimeOffset.UnixEpoch,"HS-MAU","Mẫu"),rotations.Add);frames.Add(new($"Chèn khóa {key}",rotations.Count==0?"Chèn theo BST và cập nhật chiều cao, chưa cần xoay.":string.Join(" ",rotations),[],tree.LabTree()));}
        var result=new List<LabCell>();foreach(var e in tree.Range(0,99))result.Add(new(e.Sequence.ToString(),"Duyệt giữa",true));
        string summary=$"AVL cân bằng: {(tree.IsBalanced()?"Có":"Không")}; chiều cao {tree.Height}; {result.Count} khóa.";
        frames.Add(new("Truy vấn khoảng 0–99",summary,result.ToArray(),tree.LabTree()));return new(frames.ToArray(),summary);
    }
    private static LabRun BfsDemo(FileStatus from,FileStatus to)
    {
        if(!Enum.IsDefined(from)||!Enum.IsDefined(to))throw new ArgumentException("Trạng thái không hợp lệ.");
        var frames=new List<LabFrame>();var edges=new List<LabCell>();var states=Enum.GetValues<FileStatus>();
        foreach(var u in states){var next=new List<string>();foreach(var v in states)if(Workflow.CanMove(u,v))next.Add(Labels.Status(v));edges.Add(new(Labels.Status(u),next.Count==0?"Không có cạnh ra":"→ "+string.Join(" / ",next)));}
        frames.Add(new("Đồ thị trạng thái",$"Bắt đầu: {Labels.Status(from)}; đích: {Labels.Status(to)}. Các cạnh có hướng dưới đây lấy từ Workflow.CanMove.",edges.ToArray()));
        var path=Workflow.PathTraced(from,to,(title,prev,q,h,t)=>{var cells=new LabCell[prev.Length];for(int i=0;i<prev.Length;i++)cells[i]=new(Labels.Status((FileStatus)i),prev[i]<0?"Chưa phát hiện":prev[i]==i?"Đỉnh đầu":"Trước: "+Labels.Status((FileStatus)prev[i]),prev[i]>=0);var waiting=new List<string>();for(int i=h;i<t;i++)waiting.Add(Labels.Status((FileStatus)q[i]));frames.Add(new(title,"FIFO: "+(waiting.Count==0?"rỗng":string.Join(" → ",waiting))+". Đánh dấu để không đưa cùng đỉnh vào hai lần.",cells));});
        var result=new List<LabCell>();var labels=new List<string>();foreach(var v in path){labels.Add(Labels.Status(v));result.Add(new(Labels.Status(v),"Đường đi",true));}
        string summary=path.Count==0?"Không có đường chuyển trạng thái.":string.Join(" → ",labels)+$" ({path.Count-1} cạnh).";
        frames.Add(new("Truy vết",summary,result.ToArray()));return new(frames.ToArray(),summary);
    }
}
