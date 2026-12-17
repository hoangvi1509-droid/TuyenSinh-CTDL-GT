namespace TuyenSinh.Core;

/// <summary>Một lần thẩm định đã ghi, tách khỏi kết quả hiện tại của hồ sơ.</summary>
public sealed record ReviewRound(long Sequence, DateTimeOffset Time, string ApplicantId,
    int Revision, FileStatus Outcome, string Note, CheckItem[] Items)
{
    public int IssueCount { get { int count = 0; foreach (var item in Items) if (!item.Matches) count++; return count; } }
    public ReviewRound Copy() => this with { Items = (CheckItem[])Items.Clone() };
}
