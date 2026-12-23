namespace TuyenSinh.Core;

/// <summary>Danh sách liên kết đơn, thêm cuối O(1).</summary>
public sealed class ApplicantList
{
    public sealed class Node(Applicant value) { public Applicant Value = value; public Node? Next; }
    private Node? head, tail;
    public Node Add(Applicant value)
    {
        var node = new Node(value);
        if (tail is null) head = node; else tail.Next = node;
        tail = node; return node;
    }
    public IEnumerable<Applicant> Items()
    { for (var p = head; p is not null; p = p.Next) yield return p.Value; }
}

/// <summary>Bảng băm móc xích, khóa mã hồ sơ đã chuẩn hóa.</summary>
public sealed class IdIndex
{
    private sealed class Entry(string key, ApplicantList.Node node)
    { public string Key = key; public ApplicantList.Node Node = node; public Entry? Next; }
    private Entry?[] buckets = new Entry?[127];
    private int count;
    private static int Bucket(string key, int size)
    { uint h = 2166136261; foreach (char c in key) h = unchecked((h ^ c) * 16777619); return (int)(h % (uint)size); }
    public ApplicantList.Node? Find(string key) => FindTraced(key, null);
    internal ApplicantList.Node? FindTraced(string key, Action<string,bool>? trace)
    {
        for (var p = buckets[Bucket(key, buckets.Length)]; p is not null; p = p.Next)
        {
            bool match = p.Key == key; trace?.Invoke(p.Key, match); if (match) return p.Node;
        }
        return null;
    }
    public void Add(string key, ApplicantList.Node node)
    {
        if (Find(key) is not null) throw new InvalidOperationException("Trùng mã hồ sơ.");
        if (count >= buckets.Length * 2) Resize();
        int i = Bucket(key, buckets.Length); buckets[i] = new Entry(key, node) { Next = buckets[i] }; count++;
    }
    // Chỉ đọc: phục vụ phòng học, không trả về tham chiếu nút nội bộ.
    internal int LabBucket(string key) => Bucket(key, buckets.Length);
    internal LabCell[] LabBuckets()
    {
        var result = new List<LabCell>();
        for (int i = 0; i < buckets.Length; i++)
        {
            if (buckets[i] is null) continue;
            var keys = new List<string>();
            for (var p = buckets[i]; p is not null; p = p.Next) keys.Add(p.Key);
            result.Add(new LabCell($"Ô {i}", string.Join(" → ", keys)));
        }
        return result.ToArray();
    }
    private void Resize()
    {
        var old = buckets; buckets = new Entry?[old.Length * 2 + 1];
        foreach (var first in old) { var p = first; while (p is not null) { var next = p.Next; int i = Bucket(p.Key, buckets.Length); p.Next = buckets[i]; buckets[i] = p; p = next; } }
    }
}

/// <summary>Hàng đợi vòng tự mở rộng. Xóa mã chờ cũ khi chỉnh sửa hồ sơ.</summary>
public sealed class ReviewQueue
{
    private string[] items = new string[16]; private int head, count;
    public ReviewQueue() { }
    // Dung lượng nhỏ chỉ để quan sát vòng và mở rộng trong phòng học.
    internal ReviewQueue(int capacity) { items = new string[capacity]; }
    internal (string[] Slots, int Head, int Count) LabState() => ((string[])items.Clone(), head, count);
    public int Count => count;
    public void Enqueue(string id)
    {
        if (count == items.Length) { var a = new string[items.Length * 2]; for (int i = 0; i < count; i++) a[i] = items[(head + i) % items.Length]; items = a; head = 0; }
        items[(head + count) % items.Length] = id; count++;
    }
    public string? Peek() => count == 0 ? null : items[head];
    public string? Dequeue()
    { if (count == 0) return null; string id = items[head]; items[head] = ""; head = (head + 1) % items.Length; count--; return id; }
    public void Remove(string id)
    { int n = count; for (int i = 0; i < n; i++) { var x = Dequeue()!; if (x != id) Enqueue(x); } }
    public string[] Snapshot()
    { var result = new string[count]; for (int i = 0; i < count; i++) result[i] = items[(head + i) % items.Length]; return result; }
}

/// <summary>Trie tên hồ sơ; các cạnh con lưu bằng List tự duyệt, không dùng Dictionary.</summary>
public sealed class NameTrie
{
    private sealed class Node { public List<Edge> Children = new(); public List<Applicant> Values = new(); }
    private sealed record Edge(char Symbol, Node Child);
    private readonly Node root = new();
    public static string Normalize(string value) => value.Trim().Normalize().ToUpperInvariant();
    private static Node? Child(Node node, char symbol, bool create)
    {
        foreach (var edge in node.Children) if (edge.Symbol == symbol) return edge.Child;
        if (!create) return null; var child = new Node(); node.Children.Add(new Edge(symbol, child)); return child;
    }
    public void Add(Applicant value) => Add(value.Name, value);
    /// <summary>Thêm hồ sơ dưới một khóa bất kỳ (ví dụ tên đã bỏ dấu, hoặc từng phần của tên).</summary>
    public void Add(string key, Applicant value)
    { var node = root; foreach (char c in Normalize(key)) node = Child(node, c, true)!; node.Values.Add(value); }
    /// <summary>Gỡ hồ sơ có mã <paramref name="id"/> khỏi nút kết thúc của khóa, rồi cắt các nhánh không còn dùng.
    /// O(L·σ) với L độ dài khóa, σ số cạnh con tối đa của một nút.</summary>
    public bool Remove(string key, string id)
    {
        var path = new List<Node> { root }; var node = root;
        foreach (char c in Normalize(key)) { var next = Child(node, c, false); if (next is null) return false; path.Add(next); node = next; }
        int at = -1; for (int i = 0; i < node.Values.Count; i++) if (node.Values[i].Id == id) { at = i; break; }
        if (at < 0) return false;
        node.Values.RemoveAt(at);
        for (int i = path.Count - 1; i > 0; i--)
        {
            var current = path[i];
            if (current.Values.Count > 0 || current.Children.Count > 0) break;
            var parent = path[i - 1];
            for (int j = 0; j < parent.Children.Count; j++) if (ReferenceEquals(parent.Children[j].Child, current)) { parent.Children.RemoveAt(j); break; }
        }
        return true;
    }
    public List<Applicant> Prefix(string query) => PrefixTraced(query, null);
    internal List<Applicant> PrefixTraced(string query, Action<char,bool>? trace)
    {
        var node = root; var result = new List<Applicant>();
        foreach (char c in Normalize(query)) { var next = Child(node, c, false); trace?.Invoke(c,next is not null); if (next is null) return result; node = next; }
        Collect(node, result); return result;
    }
    internal LabTreeNode LabTree() => Describe(root, "Gốc");
    private static LabTreeNode Describe(Node node, string title)
    {
        var children = new List<LabTreeNode>();
        foreach (var edge in node.Children) children.Add(Describe(edge.Child, edge.Symbol == ' ' ? "␣" : edge.Symbol.ToString()));
        var ids = new List<string>();
        foreach (var a in node.Values) ids.Add(a.Id);
        return new LabTreeNode(title, string.Join(", ", ids), children.ToArray());
    }
    private static void Collect(Node node, List<Applicant> result)
    { foreach (var a in node.Values) result.Add(a); foreach (var edge in node.Children) Collect(edge.Child, result); }
}

/// <summary>AVL cho nhật ký, khóa Sequence duy nhất tăng dần.</summary>
public sealed class AuditAvl
{
    private sealed class Node(AuditEntry value) { public AuditEntry Value = value; public Node? Left, Right; public int Height = 1; }
    private Node? root;
    private static int H(Node? n) => n?.Height ?? 0;
    private static void Refresh(Node n) => n.Height = 1 + Math.Max(H(n.Left), H(n.Right));
    private static Node RotateRight(Node y) { var x = y.Left!; y.Left = x.Right; x.Right = y; Refresh(y); Refresh(x); return x; }
    private static Node RotateLeft(Node x) { var y = x.Right!; x.Right = y.Left; y.Left = x; Refresh(x); Refresh(y); return y; }
    private static Node Insert(Node? n, AuditEntry a, Action<string>? trace = null)
    {
        if (n is null) return new Node(a);
        if (a.Sequence < n.Value.Sequence) n.Left = Insert(n.Left, a, trace);
        else if (a.Sequence > n.Value.Sequence) n.Right = Insert(n.Right, a, trace);
        else throw new InvalidOperationException("Trùng khóa nhật ký.");
        Refresh(n); int b = H(n.Left) - H(n.Right);
        if (b > 1)
        {
            bool doubleRotation = H(n.Left!.Left) < H(n.Left.Right);
            trace?.Invoke($"Nút {n.Value.Sequence}: lệch trái {b}; {(doubleRotation ? "LR: xoay trái con rồi xoay phải" : "LL: xoay phải")}.");
            if (doubleRotation) n.Left = RotateLeft(n.Left!);
            return RotateRight(n);
        }
        if (b < -1)
        {
            bool doubleRotation = H(n.Right!.Right) < H(n.Right.Left);
            trace?.Invoke($"Nút {n.Value.Sequence}: lệch phải {b}; {(doubleRotation ? "RL: xoay phải con rồi xoay trái" : "RR: xoay trái")}.");
            if (doubleRotation) n.Right = RotateRight(n.Right!);
            return RotateLeft(n);
        }
        return n;
    }
    public void Add(AuditEntry a) => root = Insert(root, a);
    internal void AddTraced(AuditEntry a, Action<string> trace) => root = Insert(root, a, trace);
    internal LabTreeNode? LabTree() => root is null ? null : Describe(root, "Gốc");
    private static LabTreeNode Describe(Node n, string position)
    {
        var children = new List<LabTreeNode>();
        if (n.Left is not null) children.Add(Describe(n.Left, "Trái"));
        if (n.Right is not null) children.Add(Describe(n.Right, "Phải"));
        return new LabTreeNode(n.Value.Sequence.ToString(), $"{position} · h={n.Height} · b={H(n.Left)-H(n.Right)}", children.ToArray());
    }
    public AuditEntry? Find(long key)
    { var n = root; while (n is not null) { if (key == n.Value.Sequence) return n.Value; n = key < n.Value.Sequence ? n.Left : n.Right; } return null; }
    public List<AuditEntry> Range(long from, long to) { var result = new List<AuditEntry>(); Walk(root, from, to, result); return result; }
    private static void Walk(Node? n, long from, long to, List<AuditEntry> result)
    { if (n is null) return; long k = n.Value.Sequence; if (k > from) Walk(n.Left, from, to, result); if (k >= from && k <= to) result.Add(n.Value); if (k < to) Walk(n.Right, from, to, result); }
    public int Height => H(root);
    public bool IsBalanced() => Check(root) >= 0;
    private static int Check(Node? n) { if (n is null) return 0; int l = Check(n.Left), r = Check(n.Right); return l < 0 || r < 0 || Math.Abs(l-r)>1 || n.Height != 1+Math.Max(l,r) ? -1 : n.Height; }
}
