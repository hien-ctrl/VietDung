using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace VietDung {
public sealed class UndoPlan {
    public Correction Patch;
    public readonly List<Correction> Changes=new List<Correction>();
}
public sealed class History {
    // Caret is absolute for standard editors and Word. A short prefix fingerprint anchors UIA edits.
    sealed class Item {
        internal Correction C;internal int At,Prefix,Hash,Tick;internal string Field;
    }
    readonly List<Item> stack=new List<Item>();
    public static int Tick(){return Environment.TickCount;}
    static uint Age(int now,int then){return unchecked((uint)(now-then));}
    public void Clear(){stack.Clear();}
    public int Count(int now){
        stack.RemoveAll(x=>Age(now,x.Tick)>15000);return stack.Count;
    }
    public int Left(int now){
        if(Count(now)==0)return 0;
        return Math.Max(1,(int)((15999-Age(now,stack.Last().Tick))/1000));
    }
    public void Push(string field,int start,string prefix,Correction correction,int now){
        var c=correction.Plain();
        if(c.From.Length==0||c.To.Length==0||c.From==c.To)return;
        Count(now);
        if(stack.Count>0&&stack.Last().Field!=field)Clear();
        if(stack.Count>=32)stack.RemoveAt(0);
        int n=Math.Min(prefix.Length,16);
        stack.Add(new Item{Field=field,At=start,C=c,Tick=now,Prefix=n,Hash=prefix.Substring(prefix.Length-n).GetHashCode()});
    }
    public void Register(string field,int caret,string before,Correction change){
        int start=caret<0?-1:caret-change.From.Length;
        Push(field,start,before.Substring(0,before.Length-change.From.Length),change,Tick());
    }
    static bool Match(Item it,string text,int pos){
        return pos>=it.Prefix&&pos+it.C.To.Length<=text.Length&&
           string.CompareOrdinal(text,pos,it.C.To,0,it.C.To.Length)==0&&
           text.Substring(pos-it.Prefix,it.Prefix).GetHashCode()==it.Hash&&
           (pos+it.C.To.Length==text.Length||!Char.IsLetterOrDigit(text[pos+it.C.To.Length]));
    }
    static int Locate(Item it,string text,int basePos){
        if(it.At>=0){int p=it.At-basePos;return Match(it,text,p)?p:-1;}
        int match=-1;
        for(int i=it.Prefix;i<=text.Length-it.C.To.Length;i++){
            if(!Match(it,text,i))continue;
            if(match>=0)return -1;
            match=i;
        }
        return match;
    }
    public static int Letters(string before,bool allowJoined=false){
        int c=0;
        while(c<before.Length&&c<32&&before[before.Length-c-1]=='l')c++;
        if(c==0||!allowJoined&&c<before.Length&&Char.IsLetterOrDigit(before[before.Length-c-1]))return 0;
        return c;
    }
    public UndoPlan Plan(string field,int caret,string before,int letters,int now){
        int n=Count(now);
        if(n==0||letters>n||letters<0||letters>0&&Letters(before,true)!=letters)return null;
        var plan=new UndoPlan();
        int basePos=caret<0?0:caret-before.Length;
        string s=before.Substring(0,before.Length-letters);
        int first=s.Length;
        for(int k=0;k<Math.Max(1,letters);k++){
            Item it=stack[n-1-k];
            if(it.Field!=field)return null;
            int pos=Locate(it,s,basePos);
            if(pos<0)return null;
            if(k==0&&letters>0&&s.Length>0&&Char.IsLetterOrDigit(s[s.Length-1])&&pos+it.C.To.Length!=s.Length)return null;
            first=Math.Min(first,pos);
            s=s.Remove(pos,it.C.To.Length).Insert(pos,it.C.From);
            plan.Changes.Add(it.C);
        }
        plan.Patch=new Correction(first,before.Substring(first),s.Substring(first),"Hoàn tác");
        return plan;
    }
    public void Commit(UndoPlan plan){stack.RemoveRange(stack.Count-plan.Changes.Count,plan.Changes.Count);}
}

public sealed class Learner {
    // Only bounded, short-lived word anchors. Never keep the sentence or typing stream.
    sealed class Anchor {
        public int At,Prefix,Tick;
        public string Word;
        public bool Finished;
    }
    const int Lifetime=45000;
    string field;
    readonly List<Anchor> anchors=new List<Anchor>();
    bool editing;
    public bool Editing{get{return editing;}}
    static readonly Regex LastWord=new Regex(@"(?:^|[\s“‘""(])([\p{L}\p{M}]{2,32})([\s.,!?…;:”“’""\)]{0,6})\z",RegexOptions.Compiled);
    static readonly Regex Sensitive=new Regex(@"(?i)[@\\{}_=<>/#\x60]|\b(?:pass(?:word|code|wd)?|pin|otp|token|api\s*key|secret|cvv|mật\s*khẩu|mat\s*khau|mã\s*xác|tài\s*khoản|username|bearer)\b|(?:\d[ .-]*){5}",RegexOptions.Compiled);
    internal static bool PossibleSelection(string text){
        return !String.IsNullOrEmpty(text)&&text.Length<=33&&Regex.IsMatch(text,@"^[\p{L}\p{M}]{2,32}[ \u00a0]?\z");
    }
    public void Clear(){anchors.Clear();field=null;editing=false;}
    public void Expire(int now){
        anchors.RemoveAll(a=>unchecked((uint)(now-a.Tick))>=Lifetime);
        if(anchors.Count==0)editing=false;
    }
    public void AfterAutomaticEdit(int caret,Correction rule){
        // Discard the part replaced by the app. Older words still belong to the user.
        if(caret>=0)anchors.RemoveAll(a=>a.At>=caret-rule.From.Length);
        else if(anchors.Count!=0)anchors.RemoveAt(anchors.Count-1);
        editing=false;
    }
    public void MarkEdit(){if(anchors.Count>0)editing=true;}
    public Rule See(Engine e,string id,string text,int caret,int now){
        return Sample(e,id,text,caret,now,true,false);
    }
    // A pause by itself never turns ordinary typing into a learned correction.
    // A completed word can be revisited. A partial word needs an explicit edit first.
    public Rule Sample(Engine e,string id,string text,int caret,int now,bool settle,bool selected){
        if(!e.Learn||String.IsNullOrEmpty(id)){Clear();return null;}
        if(id!=field){Clear();field=id;}
        Expire(now);
        if(string.IsNullOrEmpty(text))return null;
        string line=text.Substring(Math.Max(text.LastIndexOf('\n'),text.LastIndexOf('\r'))+1);
        if(!e.MayRead(line)||Sensitive.IsMatch(line)){Clear();return null;}
        var m=LastWord.Match(line);
        if(!m.Success)return null;
        var raw=m.Groups[1];
        string original=raw.Value.Normalize();
        string word=original.ToLowerInvariant();
        if(word.Length<2||word.Length>28||original.All(Char.IsUpper)||original.Skip(1).Any(Char.IsUpper)||e.Excluded(word))return null;
        int p=raw.Index;
        string[] parts=Regex.Split(line.Substring(0,p+raw.Length).TrimEnd(),@"\s+");
        for(int n=2;n<=4;n++){
            if(parts.Length<n)break;
            if(e.Excluded(String.Join(" ",parts.Skip(parts.Length-n))))return null;
        }
        int at=caret<0?-1:caret-line.Length+p;
        string prefix=Regex.Replace(line.Substring(Math.Max(0,p-24),Math.Min(24,p)).Normalize(),@"\s+"," ");
        int hash=prefix.GetHashCode();
        bool boundary=m.Groups[2].Length>0;
        var prior=anchors.FirstOrDefault(a=>a.At==at&&a.Prefix==hash);
        if(selected){
            if(prior!=null)anchors.Remove(prior);
            Remember(word,at,hash,now,false);editing=true;return null;
        }
        if(prior!=null&&prior.Word==word){
            if(boundary)prior.Finished=true;
            if(settle)editing=false;
            return null;
        }
        Rule result=null;
        if(prior!=null){
            bool changed=prior.Finished||editing;
            bool incomplete=!boundary&&(prior.Word.StartsWith(word,StringComparison.Ordinal)||word.StartsWith(prior.Word,StringComparison.Ordinal));
            bool removedOne=editing&&prior.Word.Length==word.Length+1&&prior.Word.StartsWith(word,StringComparison.Ordinal);
            if(changed&&!boundary&&(!settle||(incomplete&&!removedOne)))return null;
            if(changed&&(boundary||settle)&&Close(prior.Word,word)&&!e.Excluded(prior.Word))
                result=new Rule(prior.Word,word,"Tự học");
            anchors.Remove(prior);
        }
        if(boundary||settle||result!=null)editing=false;
        Remember(word,at,hash,now,boundary||result!=null);
        return result;
    }
    void Remember(string word,int at,int hash,int now,bool boundary){
        if(anchors.Count>=5)anchors.RemoveAt(0);
        anchors.Add(new Anchor{Word=word,At=at,Prefix=hash,Tick=now,Finished=boundary});
    }
    static string Fold(string s){
        return new string(s.Replace('đ','d').Normalize(System.Text.NormalizationForm.FormD)
            .Where(c=>System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
    }
    static bool Close(string x,string y){
        if(x==y)return false;
        if(Fold(x)==Fold(y))return true;
        if(Math.Abs(x.Length-y.Length)>2)return false;
        var d=new int[x.Length+1,y.Length+1];
        for(int i=0;i<=x.Length;i++)d[i,0]=i;
        for(int j=0;j<=y.Length;j++)d[0,j]=j;
        for(int i=1;i<=x.Length;i++)for(int j=1;j<=y.Length;j++){
            int a=d[i-1,j-1]+(x[i-1]==y[j-1]?0:1);
            if(i>1&&j>1&&x[i-1]==y[j-2]&&x[i-2]==y[j-1])a=Math.Min(a,d[i-2,j-2]+1);
            d[i,j]=Math.Min(a,1+Math.Min(d[i-1,j],d[i,j-1]));
        }
        return d[x.Length,y.Length]<=(Math.Max(x.Length,y.Length)>=4?2:1);
    }
}
}
