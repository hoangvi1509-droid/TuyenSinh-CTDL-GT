using System.Globalization;
using System.Text;

namespace TuyenSinh.Core;

/// <summary>Đọc bảng điểm HK I theo vị trí từ Tesseract TSV. Không tính lại điểm,
/// không dùng cột giữa kỳ/cuối kỳ thay cho cột ĐTBmhk. Nếu không nhận ra cấu trúc thì bỏ qua.</summary>
public static class GradeTableOcr
{
    private sealed record Word(int Page, int X, int Y, int Width, int Height, decimal Confidence, string Text, string Line = "")
    {
        public double CenterX => X + Width / 2.0;
        public double CenterY => Y + Height / 2.0;
    }
    private static string Fold(string s)
    {
        var b = new StringBuilder();
        foreach (char c in s.ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c)) b.Append(c is 'đ' or 'ð' ? 'd' : c);
        return b.ToString();
    }
    private static bool Number(Word w, out decimal value) =>
        decimal.TryParse(w.Text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value is >= 0 and <= 10;

    private static List<Word> ReadWords(string tsv)
    {
        var words = new List<Word>();
        if (tsv.Length > 2_000_000) return new();
        foreach (var line in tsv.Split('\n'))
        {
            var c = line.TrimEnd('\r').Split('\t');
            if (c.Length != 12 || c[0] != "5" || string.IsNullOrWhiteSpace(c[11])) continue;
            if (int.TryParse(c[1], out int page) && int.TryParse(c[6], out int x) && int.TryParse(c[7], out int y) && int.TryParse(c[8], out int width) && int.TryParse(c[9], out int height) && decimal.TryParse(c[10], NumberStyles.Number, CultureInfo.InvariantCulture, out decimal conf) && page > 0 && x >= 0 && y >= 0 && width > 0 && height > 0 && width < 20000 && height < 20000 && x < 20000 && y < 20000)
                words.Add(new(page, x, y, width, height, conf, c[11].Trim(), $"{c[2]}.{c[3]}.{c[4]}"));
        }
        return words.Count <= 2500 ? words : new();
    }
    public static List<OcrSuggestion> ExtractSemesterReport(string tsv)
    {
        var words=ReadWords(tsv);
        // Chỉ xử lý một trang và một bộ tiêu đề cột rõ ràng.
        Word? regular = null, mid = null, final = null, average = null;
        foreach (var w in words)
        {
            if (w.Confidence < 40) continue;
            switch (Fold(w.Text))
            {
                case "ddgtx": if (regular is not null) return new(); regular = w; break;
                case "dddggk": case "ddggk": if (mid is not null) return new(); mid = w; break;
                case "dbdgck": case "ddgck": if (final is not null) return new(); final = w; break;
                case "dbtbmhk": case "dtbmhk": if (average is not null) return new(); average = w; break;
            }
        }
        if (regular is null || mid is null || final is null || average is null || words.Count > 2500) return new();
        if (regular.Page != mid.Page || mid.Page != final.Page || final.Page != average.Page || !(regular.CenterX < mid.CenterX && mid.CenterX < final.CenterX && final.CenterX < average.CenterX)) return new();
        double headerY = average.CenterY;
        double tolerance = Math.Max(regular.Height, Math.Max(mid.Height, Math.Max(final.Height, average.Height)));
        if (Math.Abs(regular.CenterY-headerY)>tolerance || Math.Abs(mid.CenterY-headerY)>tolerance || Math.Abs(final.CenterY-headerY)>tolerance) return new();
        double midLeft = mid.CenterX - (final.CenterX-mid.CenterX)/2, finalLeft = (mid.CenterX + final.CenterX)/2, avgLeft = (final.CenterX + average.CenterX)/2;
        double avgRight = average.CenterX + (average.CenterX-final.CenterX)/2;
        // Không dùng điểm ngoài bề rộng cột hoặc từ có độ tin cậy thấp.
        var rows = new List<List<Word>>();
        // Sắp xếp chèn theo tọa độ, không dùng LINQ/Array.Sort. Trang OCR nhỏ.
        for (int i=1;i<words.Count;i++) { var w=words[i];int j=i-1;while(j>=0 && words[j].CenterY>w.CenterY){words[j+1]=words[j];j--;}words[j+1]=w; }
        foreach (var w in words)
        {
            if (w.Page != average.Page || w.CenterY <= headerY+tolerance/2 || w.CenterX > avgRight) continue;
            if (rows.Count==0 || Math.Abs(rows[^1][0].CenterY-w.CenterY)>Math.Max(3,Math.Min(rows[^1][0].Height,w.Height)*0.55)) rows.Add(new());
            rows[^1].Add(w);
        }
        var found = new decimal?[Exam2026.Subjects.Length]; var conflict = new bool[found.Length];
        foreach (var row in rows)
        {
            // Thứ tự từ trong tên môn cần đúng từ trái sang phải.
            for(int i=1;i<row.Count;i++){var w=row[i];int j=i-1;while(j>=0&&row[j].CenterX>w.CenterX){row[j+1]=row[j];j--;}row[j+1]=w;}
            var label = new StringBuilder(); var avgWords = new List<Word>(); var midWords = new List<Word>(); var finalWords = new List<Word>();
            // Vùng tên môn kết thúc bên trái tiêu đề thường xuyên. Số TT và dấu kẻ không phải tên môn.
            double subjectRight = regular.CenterX - (mid.CenterX-regular.CenterX)*0.65;
            foreach(var w in row)
            {
                if(w.CenterX<subjectRight){if(w.Confidence>=50)label.Append(w.Text).Append(' ');}
                else if(w.CenterX>=avgLeft){avgWords.Add(w);}
                else if(w.CenterX>=finalLeft){finalWords.Add(w);}
                else if(w.CenterX>=midLeft){midWords.Add(w);}
            }
            string name=Fold(label.ToString()).TrimStart('0','1','2','3','4','5','6','7','8','9');
            int index=-1;
            for(int i=0;i<found.Length;i++) if(name==Fold(Exam2026.Subjects[i]) || (i==7 && (name is "ngoaingu1tienganh" or "ngoaingu1" or "tienganh"))){index=i;break;}
            if(index<0 || conflict[index] || !SingleNumber(avgWords,out decimal value) || !SingleNumber(midWords,out _) || !SingleNumber(finalWords,out _))continue;
            if(found[index].HasValue && found[index]!=value){found[index]=null;conflict[index]=true;}else found[index]=value;
        }
        var result=new List<OcrSuggestion>();
        for(int i=0;i<found.Length;i++) if(found[i] is decimal v)result.Add(new($"t1-{i}",Exam2026.Subjects[i]+" / HK I (cột ĐTBmhk)",v.ToString(CultureInfo.InvariantCulture)));
        return result;
    }
    /// <summary>Nhận diện ba cột học kỳ I, II, cả năm; chỉ dùng tọa độ có cấu trúc rõ.
    /// Cột đánh giá lại và nhận xét nằm ngoài vùng đọc. Ô trống vẫn là ô trống.</summary>
    public static List<OcrSuggestion> ExtractAnnualTable(string tsv)=>ParseAnnual(tsv,null);

    // The same column and conflict rules feed both OCR consumers.
    public static List<AnnualCell> AnnualCells(string tsv)
        =>TranscriptCells(tsv).Where(x=>x.Column==2).ToList();

    /// <summary>Located cells from the three printed columns. Never infer an annual mark.</summary>
    public static List<AnnualCell> TranscriptCells(string tsv)
    {
        var result=new List<AnnualCell>();
        ParseAnnual(tsv,result);
        return result;
    }
    private static List<OcrSuggestion> ParseAnnual(string tsv,List<AnnualCell>? selected)
    {
        var words=Deskew(ReadWords(tsv));
        var first=new List<Word>();var second=new List<Word>();var annual=new List<Word>();
        foreach(var w in words)
        {
            if(w.Confidence<50)continue;
            string label=Fold(w.Text);
            if((label is "hki" or "hockii") || ((label is "i" or "l") && HasSemesterLabel(w)))first.Add(w);
            if((label is "hkii" or "hockiii") || ((label is "ii" or "ll") && HasSemesterLabel(w)))second.Add(w);
            if(label is "canam" or "cn")annual.Add(w);
            else if(label=="nam")
            {
                foreach(var other in words)
                    if(other.Page==w.Page && other.Confidence>=50 && Fold(other.Text)=="ca" && Math.Abs(other.CenterY-w.CenterY)<=3*Math.Max(w.Height,other.Height) && Math.Abs(other.CenterX-w.CenterX)<=Math.Max(w.Width,other.Width)*1.8 && other.CenterY<=w.CenterY+3){if(Math.Abs(other.CenterY-w.CenterY)<=Math.Max(w.Height,other.Height)*.5){int x=Math.Min(other.X,w.X);int rightEdge=Math.Max(other.X+other.Width,w.X+w.Width);annual.Add(w with { X=x,Width=rightEdge-x });}else annual.Add(w);break;}
            }
        }
        if(first.Count!=1||second.Count!=1)
        {
            // Tiêu đề một dòng ("HK I", "Học kỳ II") thường bị tách từ hoặc đọc sai số La Mã.
            var pair=SemesterPair(words,annual);
            if(pair is null)return new();
            first=[pair.Value.First];second=[pair.Value.Second];
        }
        for(int i=annual.Count-1;i>=0;i--)if(Math.Abs(annual[i].CenterY-first[0].CenterY)>Math.Max(annual[i].Height,first[0].Height)*2.5)annual.RemoveAt(i);
        if(annual.Count!=1)return new();
        var a=first[0];var b=second[0];var c=annual[0];double step=b.CenterX-a.CenterX;double step2=c.CenterX-b.CenterX;
        double height=Math.Max(a.Height,Math.Max(b.Height,c.Height));double headerY=Math.Max(a.CenterY,Math.Max(b.CenterY,c.CenterY));
        if(a.Page!=b.Page||b.Page!=c.Page||step<15||step2<step*.55||step2>step*1.8||headerY-Math.Min(a.CenterY,Math.Min(b.CenterY,c.CenterY))>height*2.5)return new();
        double left=a.CenterX-step/2, ab=(a.CenterX+b.CenterX)/2,bc=(b.CenterX+c.CenterX)/2,right=c.CenterX+step2/2;
        var rows=new List<List<Word>>();
        for(int i=1;i<words.Count;i++){var w=words[i];int j=i-1;while(j>=0&&words[j].CenterY>w.CenterY){words[j+1]=words[j];j--;}words[j+1]=w;}
        foreach(var w in words)
        {
            if(w.Page!=a.Page||w.CenterY<=headerY+height/2||w.CenterX>=right)continue;
            if(rows.Count==0||Math.Abs(rows[^1][0].CenterY-w.CenterY)>Math.Max(3,Math.Min(rows[^1][0].Height,w.Height)*.55))rows.Add(new());
            rows[^1].Add(w);
        }
        var coordinates=new Word?[Exam2026.Subjects.Length,3];
        var occurrences=new int[Exam2026.Subjects.Length];
        var values=new decimal?[Exam2026.Subjects.Length,3];var conflicts=new bool[Exam2026.Subjects.Length,3];
        foreach(var row in rows)
        {
            for(int i=1;i<row.Count;i++){var w=row[i];int j=i-1;while(j>=0&&row[j].CenterX>w.CenterX){row[j+1]=row[j];j--;}row[j+1]=w;}
            var name=new StringBuilder();List<Word>[] cells=[new(),new(),new()];
            foreach(var w in row)
            {
                if(Fold(w.Text).Length==0)continue; // vụn đường kẻ ô: | [ _
                if(w.CenterX<left){if(w.Confidence>=50)name.Append(w.Text).Append(' ');}
                else cells[w.CenterX<ab?0:w.CenterX<bc?1:2].Add(w);
            }
            string subject=Fold(name.ToString()).TrimStart('0','1','2','3','4','5','6','7','8','9');int index=SubjectIndex(subject);
            if(index<0)continue;
            occurrences[index]++;
            for(int j=0;j<3;j++)
            {
                if(conflicts[index,j]||!SingleNumber(cells[j],out var value))continue;
                coordinates[index,j]=cells[j][0];
                if(values[index,j].HasValue&&values[index,j]!=value){values[index,j]=null;conflicts[index,j]=true;}else values[index,j]=value;
            }
        }
        if(selected is not null)
        {
            for(int column=2;column>=0;column--)
                for(int i=0;i<occurrences.Length;i++)
                    if(occurrences[i]==1 && values[i,column] is decimal mark && mark==decimal.Round(mark,1) &&
                        coordinates[i,column] is Word w && w.Page==1 && w.Confidence<=100)
                        selected.Add(new AnnualCell(i,mark,w.X,w.Y,w.Width,w.Height,w.Confidence,column));
        }
        var result=new List<OcrSuggestion>();string[] keys=["t1","t2","full"];string[] labels=["HK I","HK II","Cả năm"];
        for(int i=0;i<Exam2026.Subjects.Length;i++)for(int j=0;j<3;j++)if(values[i,j] is decimal v)result.Add(new($"{keys[j]}-{i}",Exam2026.Subjects[i]+" / "+labels[j]+" (tọa độ)",v.ToString(CultureInfo.InvariantCulture)));
        return result;
        bool HasSemesterLabel(Word w)
        {
            bool hoc=false,ki=false;
            foreach(var other in words)
            {
                if(other.Page!=w.Page||other.Confidence<50||other.CenterY>=w.CenterY||w.CenterY-other.CenterY>4*Math.Max(w.Height,other.Height)||Math.Abs(other.CenterX-w.CenterX)>Math.Max(12,other.Width/2.0))continue;
                var token=Fold(other.Text);if(token=="hoc")hoc=true;if(token=="ki"||token=="ky")ki=true;if(token is "hocki" or "hocky")hoc=ki=true;
            }
            return hoc&&ki;
        }
    }
    /// <summary>Hai cột học kỳ cùng dòng với tiêu đề "Cả năm". Chỉ nhận khi có đúng hai cột bên trái cột cả năm;
    /// học kỳ I luôn đứng trước nên thứ tự trái–phải thay cho số La Mã đọc sai.</summary>
    private static (Word First,Word Second)? SemesterPair(List<Word> words,List<Word> annual)
    {
        if(annual.Count==0)return null;
        (Word,Word)? found=null;
        foreach(var year in annual)
        {
            var heads=new List<Word>();
            foreach(var w in words)
            {
                if(w.Page!=year.Page||w.Confidence<30||w.CenterX>=year.X||!SameLine(w,year))continue;
                string label=Fold(w.Text);
                if(!label.StartsWith("hk",StringComparison.Ordinal)&&!(label is "ky" or "ki" or "hocky" or "hocki"))continue;
                if(label.Length>5)continue;
                // Gộp số La Mã đứng ngay bên phải để tâm cột đúng hơn.
                Word head=w;
                foreach(var n in words)
                    if(n.Page==w.Page&&SameLine(n,w)&&n.X>=w.X+w.Width&&n.X-(w.X+w.Width)<=w.Height&&Fold(n.Text).Length is 1 or 2)head=w with{Width=n.X+n.Width-w.X};
                heads.Add(head);
            }
            if(heads.Count!=2)continue;
            if(found is not null)return null;
            found=heads[0].CenterX<heads[1].CenterX?(heads[0],heads[1]):(heads[1],heads[0]);
        }
        return found;
    }
    private static bool SameLine(Word a,Word b)=>Math.Abs(a.CenterY-b.CenterY)<=Math.Max(a.Height,b.Height)*.8;

    /// <summary>Khớp tên môn; cho phép sai đúng một ký tự (Vật lý, Địa lý, OCR nhầm) khi chỉ một môn khớp.</summary>
    private static int SubjectIndex(string name)
    {
        if(name is "ngoaingu1tienganh" or "ngoaingutienganh" or "ngoaingu1" or "tienganh")return 7;
        int near=-1;bool many=false;
        for(int i=0;i<Exam2026.Subjects.Length;i++)
        {
            string subject=Fold(Exam2026.Subjects[i]);
            if(name==subject)return i;
            if(subject.Length>=5&&!name.StartsWith("ngoaingu",StringComparison.Ordinal)&&OneEdit(name,subject)){many=near>=0;near=i;}
        }
        return many?-1:near;
    }
    private static bool OneEdit(string a,string b)
    {
        if(Math.Abs(a.Length-b.Length)>1)return false;
        int i=0;while(i<a.Length&&i<b.Length&&a[i]==b[i])i++;
        int x=a.Length-1,y=b.Length-1;while(x>=i&&y>=i&&a[x]==b[y]){x--;y--;}
        return x-i+1<=1&&y-i+1<=1;
    }
    /// <summary>Ảnh chụp hơi nghiêng: ước lượng độ dốc bằng trung vị trên các dòng Tesseract, rồi xoay lại tọa độ (tối đa khoảng 6 độ).</summary>
    private static List<Word> Deskew(List<Word> words)
    {
        var slopes=new List<double>();
        for(int i=0,start=0;i<words.Count;i++)
        {
            if(i+1<words.Count&&words[i+1].Page==words[start].Page&&words[i+1].Line==words[start].Line)continue;
            var a=words[start];var b=words[i];double run=b.CenterX-a.CenterX;start=i+1;
            // Chỉ dùng dòng dài: chênh chiều cao chữ trên dòng ngắn gây sai số lớn.
            if(run>=300)slopes.Add((b.Y+b.Height-a.Y-a.Height)/run);
        }
        if(slopes.Count<3)return words;
        slopes.Sort();double slope=slopes[slopes.Count/2];
        if(Math.Abs(slope)<.005||Math.Abs(slope)>.1)return words;
        var result=new List<Word>(words.Count);
        foreach(var w in words)result.Add(w with{X=(int)Math.Round(w.X+slope*w.CenterY),Y=(int)Math.Round(w.Y-slope*w.CenterX)});
        return result;
    }
    private static bool SingleNumber(List<Word> words,out decimal value)
    {
        value=0;return words.Count==1 && words[0].Confidence>=60 && Number(words[0],out value);
    }
}
