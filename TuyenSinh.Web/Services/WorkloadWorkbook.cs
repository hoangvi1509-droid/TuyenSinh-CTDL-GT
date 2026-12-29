using System.Globalization;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>Export only application codes, revisions, officer codes and controlled status labels.</summary>
internal static class WorkloadWorkbook
{
    private static string Local(DateTimeOffset time)=>
        time.ToOffset(Intake.Vietnam).ToString("dd/MM/yyyy HH:mm:ss",CultureInfo.InvariantCulture);

    internal static byte[] Create(Intake intake,long version,WorkPeriod period,QueuePulse pulse,
        IEnumerable<ReviewActivity> log,IEnumerable<ReviewHold> leases)
    {
        var since=QueuePulse.LowerBound(pulse.At,period);
        var results=log.Where(x=>x.Time>since && x.Time<=pulse.At &&
            x.Action.StartsWith(QueuePulse.ResultPrefix,StringComparison.Ordinal))
            .OrderBy(x=>x.Time).ThenBy(x=>x.Id).ToArray();
        var holds=leases.Where(x=>x.Until>pulse.At).OrderBy(x=>x.Until).ToArray();
        if((long)results.Length+holds.Length>1_048_575 || pulse.Officers.Length>1_048_575)
            throw new InvalidOperationException("Quá giới hạn số dòng Excel.");
        var statuses=Enum.GetValues<FileStatus>().Select(x=>Labels.Status(x)).ToHashSet(StringComparer.Ordinal);
        var seen=new Dictionary<(string Officer,string File),int>();
        var details=new List<object?[]>
        {
            new object?[]{"Cán bộ","Mã hồ sơ","Phiên bản phiếu","Hoạt động","Giờ ghi (VN)","Kết quả","Lần ghi trong kỳ","Hạn giữ (VN)"}
        };
        foreach(var row in results)
        {
            var key=(row.Officer,row.ApplicantId);
            seen.TryGetValue(key,out int prior);
            seen[key]=prior+1;
            string status=row.Action[QueuePulse.ResultPrefix.Length..];
            details.Add([row.Officer,row.ApplicantId,row.Revision,"Hoàn tất",Local(row.Time),
                statuses.Contains(status)?status:"Chưa phân loại",prior+1,null]);
        }
        foreach(var hold in holds)
            details.Add([hold.Officer,hold.ApplicantId,hold.Revision,"Đang giữ",null,null,null,Local(hold.Until)]);

        var officers=new List<object?[]>
        {
            new object?[]{"Cán bộ","Hoàn tất","Hồ sơ riêng biệt","Lượt lặp lại","Cần bổ sung","Đang giữ","Sắp hết hạn","Ghi gần nhất (VN)"}
        };
        foreach(var row in pulse.Officers)
            officers.Add([row.Code,row.Completed,row.DistinctFiles,row.RepeatResults,row.Corrected,row.Active,
                row.Expiring,row.Latest is { } at?Local(at):null]);

        var summary=new List<object?[]>
        {
            new object?[]{"Chỉ tiêu","Giá trị","Cách đọc"},
            new object?[]{"Đợt tuyển sinh",intake.Name,"Mã đợt "+intake.Id+" · Bản lưu "+version},
            new object?[]{"Khoảng thời gian",QueuePulse.PeriodLabel(period),"Giờ Việt Nam (UTC+7)"},
            new object?[]{"Từ",Local(since.AddSeconds(1)),"Tính cả giây đầu tiên"},
            new object?[]{"Đến",Local(pulse.At),"Thời điểm chốt số liệu"},
            new object?[]{"Lượt hoàn tất",results.Length,"Mỗi lần ghi kết quả tính một lượt"},
            new object?[]{"Hồ sơ riêng biệt",results.Select(x=>x.ApplicantId).Distinct(StringComparer.Ordinal).Count(),"Mỗi mã tính một lần trên toàn đợt trong kỳ"},
            new object?[]{"Lượt lặp lại",results.Length-seen.Count,"Từ lần thứ hai của cùng cán bộ trên cùng mã trong kỳ"},
            new object?[]{"Cần bổ sung",pulse.Officers.Sum(x=>x.Corrected),"Đã tính trong lượt hoàn tất"},
            new object?[]{"Đang giữ",holds.Length,"Tại thời điểm chốt, không cộng vào lượt hoàn tất"},
            new object?[]{"Sắp hết hạn",pulse.Officers.Sum(x=>x.Expiring),"Trong số đang giữ, còn tối đa 60 giây"}
        };
        return IntakeWorkbook.WriteWorkbook("Cán bộ","Chi tiết",zip=>
        {
            IntakeWorkbook.Sheet(zip,1,[28,46,67],summary);
            IntakeWorkbook.Sheet(zip,2,[24,16,22,18,18,16,18,26],officers);
            IntakeWorkbook.Sheet(zip,3,[24,32,21,18,26,28,23,26],details);
        });
    }
}
