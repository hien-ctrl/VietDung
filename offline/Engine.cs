using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace VietDung {
public class Rule {
    public string From {get;set;}
    public string To {get;set;}
    public string Group {get;set;}
    public Rule(string from,string to,string group){From=from;To=to;Group=group;}
}
public class Correction {
    public string From,To,Group;
    public int Index;
    public Correction Plain(){
        return new Correction(Index,From.TrimEnd(' ','\u00a0',',','.','!','?',':',';','…','”','’','"',')'),To.TrimEnd(' ','\u00a0',',','.','!','?',':',';','…','”','’','"',')'),Group);
    }
    public Correction(int i,string a,string b,string group){Index=i;From=a;To=b;Group=group;}
}
public class Engine {
    private static readonly List<Rule> builtins;
    static Engine(){builtins=LoadRules();}
    private readonly Dictionary<string,Rule> rules=new Dictionary<string,Rule>(StringComparer.OrdinalIgnoreCase);
    private static readonly Regex word=new Regex(@"[\p{L}\p{M}]+",RegexOptions.Compiled);
    private static readonly Regex safeWord=new Regex(@"^[\p{L}\p{M}]+( [\p{L}\p{M}]+){0,3}\z");
    private static readonly Regex protectedToken=new Regex(@"[@#\x60<>{}\[\]|_\\/=+~$%\d]|[\p{L}]\.[\p{L}]|[a-zA-Z]+-[a-zA-Z]+",RegexOptions.Compiled);
    public static bool Valid(string a,string b){return a.Length>=2&&a.Length<=40&&b.Length>=1&&b.Length<=48&&safeWord.IsMatch(a)&&safeWord.IsMatch(b)&&a!=b;}
    public int Count {get{return rules.Count;}}
    public static int Total{get{return builtins.Count;}}
    public static IEnumerable<Rule> Builtins{get{return builtins;}}
    private static List<Rule> LoadRules(){
        var list=new List<Rule>();
        foreach(string resource in new[]{"rules","extra"})
        using(var s=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(resource),Encoding.UTF8)){
            string line;
            while((line=s.ReadLine())!=null){
                string[] tok=line.Split('\t');
                if(tok.Length==3&&Valid(tok[0],tok[1]))list.Add(new Rule(tok[0],tok[1],tok[2]));
            }
        }
        return list.GroupBy(r=>r.From,StringComparer.OrdinalIgnoreCase).Select(g=>g.Last()).OrderBy(r=>r.From).ToList();
    }
    readonly HashSet<string> skips;
    readonly HashSet<string> blocked;
    public readonly bool ProtectCode;
    public readonly bool Learn;
    public bool ExcludedApp(string app){return blocked.Contains(Settings.App(app));}
    public bool Excluded(string text){return skips.Contains(text);}
    public bool MayRead(string text){
        if(!ProtectCode)return true;
        int start=Math.Max(0,text.LastIndexOf('\n')+1);
        string line=text.Substring(start);
        return line.Count(c=>c=='\x60')%2==0&&!LooksCode.IsMatch(WithoutInline(line));
    }
    static string WithoutInline(string s){return s.IndexOf('\x60')<0?s:Regex.Replace(s,@"\x60[^\x60]*\x60"," ");}
    static readonly Regex LooksCode=new Regex(@"(?:=>|==|!=|:=|\+\+|&&|\|\||[{}]|</?\w+>|^\s*(?:#include|//|/\*|def |var |let |const |class |import |function |public |private |using System)|\w+\s*=\s*\S|\b\w+\s*\([^\)]*[\x22\x27])",RegexOptions.Compiled);
    public Engine(Settings s){
        skips=new HashSet<string>(s.Exceptions,StringComparer.OrdinalIgnoreCase);
        blocked=new HashSet<string>(s.Apps,StringComparer.OrdinalIgnoreCase);
        ProtectCode=s.Code;Learn=s.Learn;
        foreach(var r in builtins){
            if((!s.Context&&r.Group=="Ngữ cảnh")||(!s.English&&r.Group=="Tiếng Anh")||(!s.Typos&&r.Group=="Gõ nhầm")||(!s.Shortcuts&&r.Group=="Viết tắt")||(!s.Accents&&r.Group=="Thêm dấu"))continue;
            rules[r.From]=r;
        }
        foreach(var r in s.Custom)rules[r.From]=r;
    }
    private static string Cased(string src,string dest){
        string[] a=src.Split(' '),b=dest.Split(' ');
        if(src.ToUpperInvariant()==src&&src.Any(Char.IsLetter))return dest.ToUpperInvariant();
        for(int i=0;i<b.Length&&i<a.Length;i++){
            if(i>0&&a.Length!=b.Length)break;
            if(a[i].Length>0&&Char.IsUpper(a[i][0]))b[i]=Char.ToUpperInvariant(b[i][0])+b[i].Substring(1);
        }
        return String.Join(" ",b);
    }
    static bool SafeAround(string text,int start,int end){
        int i=start,j=end;
        while(i>0&&!Char.IsWhiteSpace(text[i-1])){if(start-i>96)return false;i--;}
        while(j<text.Length&&!Char.IsWhiteSpace(text[j])){if(j-end>96)return false;j++;}
        return !protectedToken.IsMatch(text.Substring(i,j-i));
    }
    public Correction Find(string text){
        if(String.IsNullOrEmpty(text)||!MayRead(text))return null;
        int pos=text.Length;
        while(pos>0&&" \t\r\n\u00a0.,!?;:…»“”‘’\"'()".IndexOf(text[pos-1])>=0)pos--;
        if(pos==0||text.Length-pos>6)return null;
        int i=pos;
        Rule selected=null; int best=0;
        for(int k=0;k<4;k++){
            int end=i;
            while(i>0&&(Char.IsLetter(text[i-1])||Char.GetUnicodeCategory(text[i-1])==System.Globalization.UnicodeCategory.NonSpacingMark))i--;
            if(i==end||pos-i>48||!SafeAround(text,i,end))break;
            string key=text.Substring(i,pos-i).Replace('\u00a0',' ').Normalize();
            if(skips.Contains(key))return null;
            Rule r;
            if(rules.TryGetValue(key,out r)){
                selected=r;best=i;
                if(r.Group=="Từ điển riêng")break;
            }
            if(i<=1||(text[i-1]!=' '&&text[i-1]!='\u00a0'))break;
            i--;
        }
        if(selected==null)return null;
        string before=text.Substring(best,pos-best);
        if(selected.Group!="Từ điển riêng"&&Regex.IsMatch(before,@"\p{Ll}\p{Lu}"))return null;
        if(selected.Group=="Viết tắt"&&before==before.ToUpperInvariant())return null;
        string after=Cased(before.Replace('\u00a0',' '),selected.To);
        if(after==before||skips.Contains(before)||before.Split(' ').Any(t=>skips.Contains(t)))return null;
        return new Correction(best,before,after,selected.Group);
    }
    public Correction Tail(string text){
        if(String.IsNullOrEmpty(text)||(text[text.Length-1]!=' '&&text[text.Length-1]!='\u00a0'))return null;
        var c=Find(text);
        if(c==null)return null;
        string tail=text.Substring(c.Index+c.From.Length);
        string a=c.From,b=c.To;
        while(a.Contains(" ")&&b.Contains(" ")&&a.Substring(0,a.IndexOf(' '))==b.Substring(0,b.IndexOf(' '))){
            int n=a.IndexOf(' ')+1;
            a=a.Substring(n);b=b.Substring(n);c.Index+=n;
        }
        c.From=a+tail;c.To=b+tail;
        return c;
    }
    public string Rewrite(string text,out int count){return Rewrite(text,out count,null);}
    public string Rewrite(string text,out int count,Action<Correction,string> action){
        count=0;
        var output=new StringBuilder();
        int cursor=0,lineEnd=-1;bool skipLine=false;
        bool code=false;
        foreach(Match m in word.Matches(text)){
            for(int i=cursor;i<m.Index;i++)if(text[i]=='\x60')code=!code;
            output.Append(text,cursor,m.Index+m.Length-cursor);
            cursor=m.Index+m.Length;
            if(ProtectCode&&cursor>lineEnd){
                int boundary=text.IndexOf('\n',m.Index);lineEnd=boundary<0?text.Length:boundary;
                skipLine=LooksCode.IsMatch(WithoutInline(text.Substring(m.Index,Math.Min(lineEnd-m.Index,2048))));
            }
            if(skipLine||(ProtectCode&&code)||m.Length>48||!SafeAround(text,m.Index,cursor))continue;
            int n=Math.Min(output.Length,200);
            var correction=Find(output.ToString(output.Length-n,n));
            if(correction==null)continue;
            output.Length-=correction.From.Length;
            correction.Index=output.Length;
            output.Append(correction.To);
            if(action!=null){int len=Math.Min(220,output.Length);action(correction,output.ToString(output.Length-len,len));}
            count++;
        }
        output.Append(text,cursor,text.Length-cursor);
        return output.ToString();
    }
}
}
