using SkiaSharp;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>Private, on-demand downloads. Resolve identity and intake exclusively from the session.</summary>
public static class SelectionDocuments
{
    public static IResult ListFile(HttpContext context,IntakeDirectory directory,DemoAccounts accounts)
    {
        context.Response.Headers.CacheControl="private, no-store";
        try
        {
            accounts.RequireAdmin(context.User);
            var store=directory.For(context.User);
            var board=store.RoundHistory(context.User,accounts);
            if(board.Published is not { } live)return Results.NotFound();
            var bytes=Workbook(board,store.CurrentIntake().Name);
            accounts.RequireAdmin(context.User);
            return Results.File(bytes,"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",$"Xet_tuyen_mau_{store.IntakeId}_{live.Id}.xlsx");
        }
        catch(UnauthorizedAccessException){return Results.Forbid();}
        catch(InvalidOperationException){return Results.Conflict();}
    }
    public static IResult LetterFile(HttpContext context,IntakeDirectory directory,DemoAccounts accounts)
    {
        context.Response.Headers.CacheControl="private, no-store";
        try
        {
            var store=directory.For(context.User);
            var seat=store.MyDecision(context.User,accounts);
            if(seat is not { State:SeatState.Accepted or SeatState.Offered })return Results.NotFound();
            byte[] bytes=Letter(seat,store.CurrentIntake().Name);
            accounts.RequireCandidate(context.User);
            return Results.File(bytes,"application/pdf",$"Giay_bao_mau_{store.IntakeId}_{seat.RunId}.pdf");
        }
        catch(UnauthorizedAccessException){return Results.Forbid();}
        catch(InvalidOperationException){return Results.Conflict("Chưa thể tạo giấy báo. Hãy kiểm tra dữ liệu và phông chữ trên máy chủ.");}
    }
    internal static byte[] Workbook(RoundBoard board,string intake)
    {
        var live=board.Published??throw new InvalidOperationException("Chưa công bố.");
        return IntakeWorkbook.WriteWorkbook("Trúng tuyển mẫu","Dự bị và từ chối",zip=>{
            var summary=new List<object?[]>{
                new object?[]{"Đợt mô phỏng","Lần xét","Cấu hình","Kho hồ sơ"},
                new object?[]{intake,live.Id,live.Plan,live.Workspace}};
            foreach(var state in Enum.GetValues<SeatState>())summary.Add([SeatDecision.Label(state),board.Decisions.Count(x=>x.State==state)]);
            IntakeWorkbook.Sheet(zip,1,[52,20,20,20],summary);
            object?[] columns=["Mã hồ sơ","Họ tên","Hạng","Điểm","Nguyện vọng","Mã ngành","Ngành","NV","Vòng","Trạng thái","Phản hồi (giờ VN)"];
            var admitted=new List<object?[]>{columns};var reserve=new List<object?[]>{columns};
            foreach(var d in board.Decisions)
            {
                if(d.State==SeatState.Unplaced)continue;
                var sheet=d.State is SeatState.Offered or SeatState.Accepted?admitted:reserve;
                sheet.Add([d.Original.Id,d.Name,d.Original.Rank,d.Original.Points,string.Join(" → ",d.Original.Choices),
                    d.Track,d.Title,d.Preference,d.Round,SeatDecision.Label(d.State),d.RepliedAt?.ToOffset(Intake.Vietnam).ToString("dd/MM/yyyy HH:mm:ss")]);
            }
            int[] widths=[32,35,12,12,32,18,38,9,10,24,26];
            IntakeWorkbook.Sheet(zip,2,widths,admitted);
            IntakeWorkbook.Sheet(zip,3,widths,reserve);
        });
    }

    private static SKTypeface Typeface(bool bold)
    {
        string folder=Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string[] paths=[Path.Combine(folder,bold?"arialbd.ttf":"arial.ttf"),
            "/usr/share/fonts/truetype/dejavu/DejaVuSans"+(bold?"-Bold":"")+".ttf",
            "/usr/share/fonts/truetype/liberation2/LiberationSans-"+(bold?"Bold":"Regular")+".ttf",
            "/System/Library/Fonts/Supplemental/Arial"+(bold?" Bold":"")+".ttf"];
        foreach(var path in paths)if(File.Exists(path) && SKTypeface.FromFile(path) is { } font)return font;
        throw new InvalidOperationException("Thiếu Arial hoặc DejaVu Sans.");
    }
    internal static byte[] Letter(SeatDecision d,string intake)
    {
        if(d.State is not (SeatState.Offered or SeatState.Accepted))throw new InvalidOperationException("Không có giấy báo.");
        using var output=new MemoryStream();
        using var regular=Typeface(false);using var bold=Typeface(true);
        using var pdf=SKDocument.CreatePdf(output);
        var canvas=pdf.BeginPage(595,842);
        using var paint=new SKPaint{IsAntialias=true};
        var ink=new SKColor(23,52,82);var teal=new SKColor(9,105,93);
        void Box(float x,float y,float w,float h,SKColor color){paint.Color=color;canvas.DrawRect(x,y,w,h,paint);}
        void Text(string value,float x,float y,float size,float width,bool strong=false,SKColor? color=null)
        {
            using var font=new SKFont(strong?bold:regular,size);
            while(font.Size>9 && font.MeasureText(value)>width)font.Size-=0.5f;
            paint.Color=color??ink;
            if(font.MeasureText(value)>width)
            {
                int i=value.Length/2;
                canvas.DrawText(value[..i],x,y-6,SKTextAlign.Left,font,paint);
                canvas.DrawText(value[i..],x,y+7,SKTextAlign.Left,font,paint);
            }
            else canvas.DrawText(value,x,y,SKTextAlign.Left,font,paint);
        }
        Box(0,0,595,12,teal);
        Text("TUYỂN SINH    /    BÀI TẬP CTDL & GT",44,62,11,350,true,teal);
        Text($"MẪU   #{d.RunId}",440,62,11,114,true,teal);
        Text("Giấy báo trúng tuyển",44,125,29,500,true);
        Text("MÔ PHỎNG  ·  KHÔNG CÓ GIÁ TRỊ TUYỂN SINH",44,154,12,504,true,new SKColor(164,54,39));
        Text(intake,44,203,16,504,true);
        Text($"Vòng {d.Round}   /   Ngày mời {d.OfferedAt.ToOffset(Intake.Vietnam):dd/MM/yyyy}   /   Giờ Việt Nam",44,229,12,502);
        void Row(int n,string key,string value)
        {
            int y=280+n*49;
            Box(44,y+15,507,1,new SKColor(214,225,230));
            Text(key,44,y,11,118);Text(value,175,y,13,375,true);
        }
        Row(0,"Thí sinh",d.Name);Row(1,"Mã hồ sơ",d.Original.Id);
        Row(2,"Ngành",$"{d.Track} · {d.Title}");Row(3,"Nguyện vọng",$"NV{d.Preference}");
        Row(4,"Tổng điểm",$"{d.Original.Points:0.##} / 30");
        Row(5,"Trạng thái",SeatDecision.Label(d.State));
        Box(44,580,507,96,new SKColor(234,245,242));
        Text(d.State==SeatState.Accepted?"Đã ghi nhận xác nhận nhập học.":"Bạn cần trả lời trên cổng thí sinh.",60,614,14,475,true,teal);
        Text(d.RepliedAt is { } at?$"Thời điểm xác nhận {at.ToOffset(Intake.Vietnam):HH:mm dd/MM/yyyy} (giờ Việt Nam).":
            "Chọn nhận hoặc từ chối suất. Giấy báo này chưa xác nhận nhập học.",60,646,11,475);
        Text("Sử dụng dữ liệu giả lập. Tra cứu trạng thái mới nhất tại cổng thí sinh.",44,776,11,500);
        pdf.EndPage();pdf.Close();return output.ToArray();
    }
}
