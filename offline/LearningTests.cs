using System;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using VietDung;

internal static class LearningTests {
    internal static void Run(Action<bool,string> ok){
        var e=new Engine(new Settings());
        var l=new Learner();
        var s=new Settings();
        ok(s.Word&&s.Browser&&s.Chat&&s.Others&&s.Learn,"Default groups enabled");
        int now=0;
        Func<string,bool,bool,Rule> capture=(text,final,selected)=>l.Sample(e,"test",text,text.Length,now+=310,final,selected);
        Func<string,Rule> end=t=>capture(t,true,false);
        Rule r;
        capture("em viêen",false,false);
        l.MarkEdit();
        capture("em viê",false,false);
        capture("em viên",false,false);
        r=end("em viên");
        ok(r!=null&&r.From=="viêen"&&r.To=="viên","Backspace and settle with no initial space");
        ok(end("em viên ")==null&&end("em viên  ")==null,"Space after settle counts once");
        l.Clear();capture("nhậpp",false,false);l.MarkEdit();
        ok(end("nhập")!=null,"Removing repeated letter without space");
        l.Clear();end("th");capture("tha",false,false);
        ok(end("than ")==null,"Normal typing with a pause is not a correction");
        l.Clear();end("Tôi viêen ");end("Tôi viêen đnag ");
        l.AfterAutomaticEdit("Tôi viêen đnag ".Length,e.Tail("Tôi viêen đnag "));
        ok(end("Tôi viên ")!=null,"Learn earlier word after another automatic correction");
        l.Clear();end("Tôi viêen ");end("Tôi viêen rồi ");r=end("Tôi viên ");
        ok(r!=null&&r.From=="viêen","Earlier word correction");
        l.Clear();capture("sinh viêen",false,true);r=end("sinh viên");
        ok(r!=null&&r.To=="viên","Select and retype without space");
        l.Clear();end("bạn viêen,\u00a0");r=end("bạn viên.");
        ok(r!=null&&r.From=="viêen","Punctuation and NBSP");
        l.Clear();end("viêen ");r=end("vie\u0302n ");
        ok(r!=null&&r.To=="viên","Unicode normalization");
        l.Clear();end("sinh viêen ");
        ok(end("sang viên ")==null,"Different prefix not paired");
        l.Clear();end("không ");ok(end("công trình ")==null,"Different word position");
        l.Clear();end("viêen ");ok(end("chương ")==null,"Unrelated text not learned");
        l.Clear();end("tôi viêen ");now+=46000;ok(end("tôi viên ")==null,"Expiry after 45 seconds");
        l.Clear();end("đpẹ ");now+=28000;ok(end("đẹp ")!=null,"Revisit after 28 seconds");
        l.Clear();end("mật khẩu viêen ");ok(end("mật khẩu viên ")==null,"Sensitive line rejected");
        l.Clear();end("addr@viêen ");ok(end("addr@viên ")==null,"Email not learned");
        l.Clear();end("let x = viêen ");ok(end("let x = viên ")==null,"Code not learned");
        l.Clear();end("VIÊEN ");ok(end("viên ")==null,"All caps skipped");
        var skip=new Settings();skip.Exclude("viêen");var rules=new Engine(skip);
        l.Clear();l.See(rules,"sk","viêen ",6,500);
        ok(l.See(rules,"sk","viên ",5,600)==null,"Exception not learned");
        l.Clear();l.See(e,"ui","sinh viêen\u00a0",-1,1000);
        ok(l.See(e,"ui","sinh viên ",-1,1200)!=null,"UIA relative caret");
        l.Clear();l.See(e,"ui","sinh viêen ",-1,1000);
        ok(l.See(e,"ui2","sinh viên ",-1,1200)==null,"Different UIA control");
        var item=s.Observe("viêen","viên",1);s.Observe("viêen","viên",1);
        ok(!item.Ready&&item.Manual==0,"Two automatic edits never count as manual");
        item=s.Observe("VIÊEN","VIÊN",0);
        ok(item.Manual==1&&!item.Ready&&item.Summary.Contains("1/2"),"First manual edit shown");
        string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        string path=Path.Combine(folder,"ho-so-1.2.tsv"),legacy=Path.Combine(folder,"ho-so-1.1.tsv");
        Directory.CreateDirectory(folder);
        try{
            s.FilePath=path;s.Save();
            var next=new Settings{FilePath=path};next.Load();
            var second=next.Observe("viêen","viên",0);
            ok(second.Ready&&second.Manual==2&&second.Summary.Contains("2/2"),"Second edit after restart");
            next.Add("viêen","viên");next.Save();
            var final=new Settings{FilePath=path};final.Load();
            ok(!final.Stats[0].Ready&&new Engine(final).Tail("viêen ").To=="viên ","Approved rule survives restart");
            File.Delete(path);
            File.WriteAllText(legacy,"VietDung-1.1\nflags\t1110001110111\napp\tmyprivate\nlog\tviêen\tviên\t2\t0\t0\t0\n",Encoding.UTF8);
            var migrate=new Settings{FilePath=path};migrate.Load();
            ok(migrate.Word&&migrate.Others&&migrate.Browser&&migrate.Chat&&migrate.Apps.Contains("myprivate")&&migrate.Stats.Single().Ready,"1.1 data migrated with default groups and exclusions");
            string imported=Path.Combine(folder,"browser.tsv");
            File.WriteAllText(imported,"VietDung-1.2\nlog\tsaii\tsai\t1\t0\t0\t0\n",Encoding.UTF8);
            migrate.Read(imported,true);migrate.Read(imported,true);
            ok(migrate.Stats.Single(x=>x.From=="saii").Manual==1,"Repeated import counts once");
            File.WriteAllText(imported,"VietDung-1.2\nlog\tsaii\tsai\t2\t0\t0\t0\n",Encoding.UTF8);
            migrate.Read(imported,true);File.Delete(imported);
            ok(migrate.Stats.Single(x=>x.From=="saii").Ready,"Web import upgraded to 2/2");
            migrate.Browser=false;migrate.Save();var check=new Settings{FilePath=path};check.Load();
            ok(!check.Browser&&File.ReadAllText(legacy).StartsWith("VietDung-1.1"),"Keep 1.2 group preference and old profile");
        }finally{File.Delete(path);File.Delete(legacy);Directory.Delete(folder);}
    }
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    internal static void NativeField(IntPtr field,int owner,Live live,Action<bool,string> ok){
        Func<bool> own=delegate{int id;GetWindowThreadProcessId(field,out id);return id==owner&&owner==live.TestOnlyProcess;};
        if(!own())throw new Exception("Unexpected process");
        int caret;string orig=Native.Read(field,out caret);
        var state=new Settings();live.Observe=delegate(string a,string b,int kind){state.Observe(a,b,kind);};
        Action<string> put=delegate(string content){
            if(!own())throw new Exception("Fixture closed");
            SendMessage(field,0xb1,new IntPtr(-1),new IntPtr(-1));
            SendMessage(field,0xb1,new IntPtr(0x7fff),new IntPtr(0x7fff));
            int at;string text=Native.Read(field,out at);
            if(text==null||!Native.Replace(field,at,new Correction(0,text,content,""),own))throw new Exception("Fixture write failed");
        };
        try{
            for(int k=0;k<2;k++){
                string prefix=k==0?"sinh ":"em ";
                put(prefix+"viêen");
                SendMessage(field,0xb1,new IntPtr(prefix.Length),new IntPtr(prefix.Length+5));
                bool selected;string old=Native.Read(field,out caret,true,out selected);
                ok(selected&&old==prefix+"viêen"&&Native.Read(field,out caret)==null,"Selection available only to learning path");
                old=Native.Read(field,out caret,true,out selected);
                live.LearnSample("fixture",old,caret,selected);
                put(prefix+"viên ");
                string revised=Native.Read(field,out caret);
                live.Correct("fixture",revised,caret,false,false,c=>false);
                live.Correct("fixture",revised,caret,false,false,c=>false);
                ok(state.Stats.Count==1&&state.Stats[0].Manual==k+1&&state.Stats[0].Ready==(k==1),"Native correction "+(k+1)+"/2");
            }
            var rule=state.Stats.Single();state.Add(rule.From,rule.To);
            live.Rules=new Engine(state);put("viêen ");
            string example=Native.Read(field,out caret);
            ok(live.Correct("fixture",example,caret,false,false,c=>Native.Replace(field,caret,c,own))&&Native.Read(field,out caret)=="viên ","Learned rule in native field");
        }finally{put(orig);}
    }
}
