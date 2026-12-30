using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.Features;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record DocumentUploadReply(bool Ok,string Message,PhotoMetrics? Measurements=null,
    string PageInfo="",PreflightResult? Report=null);

// The document payload travels over ordinary authenticated HTTP, not a Blazor circuit.
// No temporary application-level upload token, no automatic save or retry.
public static class DocumentUploadEndpoints
{
    private static readonly SemaphoreSlim Slots=new(4,4);
    public static IResult Token(HttpContext http,IAntiforgery csrf,DemoAccounts accounts)
    {
        if(!accounts.IsActive(http.User))return Results.Unauthorized();
        return Results.Json(new {Token=csrf.GetAndStoreTokens(http).RequestToken});
    }

    public static async Task<IResult> Handle(HttpContext http,IAntiforgery csrf,DemoAccounts accounts,
        IntakeDirectory directory,LocalOcrService ocr,ILogger<LocalOcrService> log)
    {
        IResult Reply(bool ok,string message,int status=200)=>Results.Json(new DocumentUploadReply(ok,message),statusCode:status);
        var request=http.Request;
        const long limit=SqliteWorkspaceStore.MaxDocumentBytes+64*1024;
        if(!accounts.IsActive(http.User))return Reply(false,"Phiên đã hết hạn.",401);
        if(!request.Headers.ContainsKey("RequestVerificationToken"))return Reply(false,"Thiếu mã xác nhận thao tác.",400);
        try{await csrf.ValidateRequestAsync(http);}
        catch(AntiforgeryValidationException){return Reply(false,"Phiên xác nhận đã thay đổi. Mở lại cửa sổ kiểm tra.",400);}
        if(!request.HasFormContentType || request.ContentLength is >limit)return Reply(false,"Tệp tối đa 10 MB.",413);
        var size=http.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if(size is {IsReadOnly:false})size.MaxRequestBodySize=limit;
        if(!await Slots.WaitAsync(0,http.RequestAborted))return Reply(false,"Đang có nhiều lượt tải. Hãy thử lại.",429);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));
        var ct=timeout.Token;
        try
        {
            var form=await request.ReadFormAsync(new FormOptions{MultipartBodyLengthLimit=limit,
                ValueLengthLimit=512,ValueCountLimit=8,MultipartHeadersLengthLimit=8192},ct);
            if(form.Files.Count!=1 || form.Files.GetFile("file") is not { } file ||
               file.Length is <=0 or >SqliteWorkspaceStore.MaxDocumentBytes ||
               !int.TryParse(form["intake"],out int intake) || !int.TryParse(form["revision"],out int revision) ||
               !long.TryParse(form["version"],out long version))
                return Reply(false,"Tệp hoặc phiên bản hồ sơ không hợp lệ.",400);
            string id=form["id"].ToString(),kind=form["kind"].ToString(),mode=form["mode"].ToString();
            if(id.Length is <1 or >128 || !SqliteWorkspaceStore.Kinds.Contains(kind) || mode is not ("scan" or "save"))
                return Reply(false,"Lựa chọn chứng từ không hợp lệ.",400);
            string name=Path.GetFileName(file.FileName.Replace('\\','/'));
            if(name.Length is <1 or >200)return Reply(false,"Tên tệp không hợp lệ.",400);
            accounts.RequireIntake(http.User,intake);accounts.RequireDocument(http.User,id);
            var store=directory.For(http.User);
            var current=store.LoadOrCreate();
            if(current.Version!=version || current.Workspace.Find(id) is not { } applicant ||
               applicant.Revision!=revision || applicant.Status is not (FileStatus.Pending or FileStatus.NeedsCorrection))
                return Reply(false,"Hồ sơ đã thay đổi. Làm mới danh sách trước khi thử lại.",409);
            RuntimeTrace.Write(mode=="scan"?"http-scan-start":"http-save-start");
            await using var input=file.OpenReadStream();
            if(mode=="scan")
            {
                var scan=await ocr.PreviewStreamAsync(name,file.Length,_=>input,ct);
                accounts.RequireIntake(http.User,intake);accounts.RequireDocument(http.User,id);
                string pages=Path.GetExtension(name).Equals(".pdf",StringComparison.OrdinalIgnoreCase)
                    ?scan.PageCount is int count?$"PDF · {count} trang · đã đọc {scan.Pages.Length} trang":"Chưa đếm được trang PDF. Chỉ đọc trang đầu."
                    :"";
                RuntimeTrace.Write("http-scan-complete");
                return Results.Json(new DocumentUploadReply(true,"Đã kiểm tra nội dung. Chưa lưu chứng từ.",
                    PageInfo:pages,Report:DocumentPreflight.Inspect(scan)));
            }
            var bytes=new byte[checked((int)file.Length)];
            await input.ReadExactlyAsync(bytes,ct);
            ct.ThrowIfCancellationRequested();
            accounts.RequireIntake(http.User,intake);accounts.RequireDocument(http.User,id);
            store.SaveBatch(http.User,accounts,version,id,revision,[new(name,kind,bytes)]);
            RuntimeTrace.Write("http-save-complete");
            return Reply(true,"Đã lưu chứng từ. Chưa thẩm định.");
        }
        catch(OperationCanceledException){return Reply(false,"Lượt xử lý đã dừng hoặc quá thời gian. Làm mới danh sách nếu đang lưu.",408);}
        catch(UnauthorizedAccessException){return Reply(false,"Phiên không còn quyền thao tác với hồ sơ này.",403);}
        catch(Exception e) when(e is ArgumentException or InvalidOperationException){return Reply(false,e.Message,400);}
        catch(Exception e) when(e is IOException or InvalidDataException)
        {return Reply(false,"Không đọc được tệp. Hãy kiểm tra lại định dạng hoặc chọn lại.",400);}
        catch(Exception e){log.LogWarning("Document HTTP operation failed: {Type}",e.GetType().Name);return Reply(false,"Chưa hoàn tất thao tác. Làm mới danh sách và thử lại.",500);}
        finally{RuntimeTrace.Write("http-document-finished");Slots.Release();}
    }
}
