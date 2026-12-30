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
        var c=correction.Group=="AI"?new Correction(correction.Index,correction.From.TrimEnd(' ','\u00a0'),correction.To.TrimEnd(' ','\u00a0'),"AI"):correction.Plain();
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
    string last,field;int previous,stamp,fingerprint;
    public void Clear(){last=null;field=null;}
    public void Expire(int now){if(last!=null&&unchecked((uint)(now-stamp))>20000)Clear();}
    static readonly Regex LastWord=new Regex(@"(?:^|\s)(\p{L}{2,22})[ \u00a0]\z",RegexOptions.Compiled);
    // Compare only two successive word boundaries. No document or raw keystroke log.
    public Rule See(Engine engine,string id,string text,int caret,int now){
        if(!engine.Learn||!engine.MayRead(text)){Clear();return null;}
        var m=LastWord.Match(text);
        if(!m.Success){Clear();return null;}
        string next=m.Groups[1].Value.ToLowerInvariant();
        if(engine.Excluded(next)||m.Groups[1].Value.All(Char.IsUpper)){Clear();return null;}
        int start=m.Groups[1].Index;
        int pos=caret<0?-1:caret-text.Length+start;
        int hash=text.Substring(Math.Max(0,start-22),Math.Min(22,start)).GetHashCode();
        Rule result=null;
        if(last!=null&&last!=next&&field==id&&previous==pos&&fingerprint==hash&&unchecked((uint)(now-stamp))<20000&&Close(last,next))
            result=new Rule(last,next,"Tự học");
        last=next;field=id;previous=pos;fingerprint=hash;stamp=now;
        return result;
    }
    static bool Close(string x,string y){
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
