using System.Globalization;
using System.Text;

namespace TuyenSinh.Core;

public enum Similarity { SameNameAndBirth, NameTypo, SwappedDate, SharedDocument, SimilarImage }

/// <summary>Flags for human review only. A shared phone number or name is never sufficient.</summary>
public static class DuplicateScreening
{
    public static string Fold(string text)
    {
        var key=new StringBuilder();
        foreach(char c in text.Normalize(NormalizationForm.FormD).ToUpperInvariant())
            if(char.IsLetterOrDigit(c))key.Append(c=='Đ'?'D':c);
        return key.ToString();
    }

    // Two pointers, at most one insertion, deletion or substitution. O(L) time and O(1) extra space.
    private static bool OneEdit(string a,string b)
    {
        if(Math.Min(a.Length,b.Length)<6 || Math.Abs(a.Length-b.Length)>1)return false;
        if(a.Length>b.Length)(a,b)=(b,a);
        int i=0,j=0;
        bool used=false;
        while(i<a.Length && j<b.Length)
        {
            if(a[i]==b[j]){i++;j++;continue;}
            if(used)return false;
            used=true;j++;
            if(a.Length==b.Length)i++;
        }
        return used?j==b.Length:j+1==b.Length;
    }

    public static Similarity? Compare(Applicant left,Applicant right)
    {
        if(left.Id==right.Id || left.Registration is not { } a || right.Registration is not { } b)return null;
        if(!DateOnly.TryParseExact(a.BirthDate,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var dayA) ||
           !DateOnly.TryParseExact(b.BirthDate,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var dayB))return null;
        var x=Fold(left.Name);var y=Fold(right.Name);
        if(x.Length==0 || y.Length==0)return null;
        if(x==y && dayA==dayB)return Similarity.SameNameAndBirth;
        string school=Fold(a.School);
        if(school.Length==0 || school!=Fold(b.School))return null;
        if(dayA==dayB && OneEdit(x,y))return Similarity.NameTypo;
        if(x==y && dayA.Year==dayB.Year && dayA.Month==dayB.Day && dayA.Day==dayB.Month)
            return Similarity.SwappedDate;
        return null;
    }
}
