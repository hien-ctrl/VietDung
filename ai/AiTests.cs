using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using VietDung;

class AiTests {
    public sealed class Mock:HttpMessageHandler {
        public string Address,Body,Auth,Finish="stop",Answer="Tôi đang học.",Raw;
        public int Calls,Delay,Code=200;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancel){
            Calls++;
            Body=await request.Content.ReadAsStringAsync().ConfigureAwait(false);
            Address=request.RequestUri.AbsoluteUri;
            Auth=request.Headers.Authorization.ToString();
            if(Delay>0)await Task.Delay(Delay,cancel).ConfigureAwait(false);
            if(Code<0)throw new HttpRequestException("Test only");
            var json=new JavaScriptSerializer();
            var reply=Raw??json.Serialize(new{choices=new[]{new{message=new{content=json.Serialize(new{text=Answer})},finish_reason=Finish}}});
            return new HttpResponseMessage((HttpStatusCode)Code){Content=new StringContent(reply,Encoding.UTF8,"application/json")};
        }
    }
    const string seed="Tôi đnag học.";
    static AiOptions Setup(int provider){
        return new AiOptions{Provider=provider,Key="unit-test-only-0123456",Model=AiOptions.Models[provider]};
    }
    public static void Run(Action<bool,string> check){
        var settings=new Settings();settings.Exclude("Vườn Hồng");settings.Exclude("SPKT");
        var engine=new Engine(settings);
        var plain=new Engine(new Settings());
        string issue="vườn hồng đpẹ trong ảnh này", fixedText="Vườn Hồng đẹp trong ảnh này";
        int count;
        check(plain.Rewrite(issue,out count)=="vườn hồng đẹp trong ảnh này"&&count==1,"Dictionary typo inside sentence");
        check(plain.Tail("vườn hồng đpẹ ").To=="đẹp "&&plain.Tail("tôi hcọ ").To=="học ","Typing transposed Vietnamese letters");
        check(plain.Rewrite("cho ai hiêu rồi mà",out count)=="cho ai hiểu rồi mà"&&plain.Rewrite("danh hiêu",out count)=="danh hiệu","Context for hieu");
        check(AiText.Sentence(issue+" ",plain,true)==issue&&AiText.Sentence(issue+" ",engine,true)==null,"AI-only source and exclusion");
        check(AiText.Sentence("đpẹ ",plain,true)=="đpẹ"&&AiText.Sentence("đpẹ trai ",plain,true)=="đpẹ trai"&&AiText.Sentence("đpẹ ",plain)==null,"AI-only short word opt-in");
        check(AiText.Sentence("123456 ",plain,true)==null&&AiText.Sentence("mật khẩu ",plain,true)==null,"AI-only privacy");
        check(AiText.AutoText(issue,fixedText+".")==fixedText&&AiText.AutoText(issue,fixedText)==fixedText,"Capitalization and trailing period can accompany typo");
        check(AiText.AutoText("đpẹ","đẹp.")=="đẹp"&&AiText.AutoText("đpẹ?","đẹp.")=="đẹp?","Preserve original ending");
        check(AiText.AutoText(issue,fixedText+" giới.")==null&&AiText.AutoText("Gửi cho Hà","Gửi cho Hạ.")==null,"Reject inserted words and changed proper names");
        var only=Setup(0);only.OnlyAi=true;
        var noLocal=new Live{Active=true,AI=only,Rules=plain};
        int replacements=0;
        noLocal.Correct("local","đpẹ ",4,false,false,c=>{replacements++;return true;});
        check(replacements==0,"AI-only bypasses automatic local replacement");
        noLocal.AI=null;
        noLocal.Correct("local","đpẹ ",4,false,false,c=>{replacements++;return true;});
        check(replacements==1,"Hybrid dictionary active");
        var transport=new Mock{Answer=fixedText+"."};
        using(var client=new AiClient(transport)){
            client.Reset(only);
            var reply=client.Check(only,AiText.Sentence(issue,plain,true),CancellationToken.None).Result;
            var body=(Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(transport.Body);
            var sent=(Dictionary<string,object>)((object[])body["messages"])[1];
            check((string)sent["content"]==issue&&AiText.AutoText(issue,reply.Text)==fixedText,"Unmodified original sent to simulated provider and accepted");
        }
        check(AiText.Minor("Tôi suy nghỉ.","Tôi suy nghĩ.")&&AiText.Minor("toi dang hoc","tôi đang học")&&AiText.Minor("Tôi uống sửa.","Tôi uống sữa."),"Aligned accent changes");
        check(AiText.Minor(seed,"Tôi đang học.")&&AiText.Minor("They are studnets.","They are students."),"Transposition EN and VI");
        check(!AiText.Minor("Gửi bài cho Hà","Gửi bài cho Hạ")&&!AiText.Minor("Tôi sẽ đi","Tôi sẽ không đi")&&!AiText.Minor("I have 3 books.","I have 4 books."),"Block name, inserted words and number changes");
        check(!AiText.Minor("Tôi ở đây","Tôi ở đây.")&&!AiText.Minor("Tôi đi học","Tôi đi ngủ"),"Block punctuation changes and rewrites");
        check(AiText.Sentence("Câu trước. Tôi đnag học. ",engine)==seed,"Only last sentence");
        check(AiText.Sentence("quá ngắn ",engine)==null&&AiText.Sentence("đây là câu "+new String('à',170),engine)==null,"Sentence length limits");
        check(!AiText.CanSend("Đây là Vườn Hồng.",engine)&&!AiText.CanSend("Tôi đã học spkt",engine),"Word and phrase exclusions");
        foreach(string sensitive in new[]{"mail user@example.com","Mã OTP 8888","đây là 090 1234 567","https://example.org","Mật khẩu của tôi","Đây là số thẻ","Đây là mat khau","Bearer abc.abc","var a = b;","git commit --amend #x","sk-" + new string('T', 24),"Nhắn 12345","abc\u202E abc","text " + (char)0})
            check(!AiText.CanSend(sensitive,engine),"Privacy guard");
        check(!AiText.CanSend(new string('x',2001),engine)&&AiText.CanSend("How are you doing?",engine),"Manual length and plain English");
        var scope=Setup(0);scope.Auto=true;
        check(!scope.Allowed("notepad"),"No external consent by default");
        scope.Outside=true;scope.Apps="notepad, WINWORD.exe";
        check(scope.Allowed("WinWord")&&scope.Allowed("notepad")&&!scope.Allowed("chrome")&&!scope.Allowed("notepadd"),"Exact process opt-in");
        check(!Live.Matches("one",10,seed,"two",10,seed)&&!Live.Matches("one",10,seed,"one",9,seed)&&!Live.Matches("one",10,seed,"one",10,seed+" "),"Reject stale focus/caret/text");
        var p=AiText.Patch(seed,"Tôi đang học."," ");
        check(p.From=="đnag học. "&&p.To=="đang học. ","Keep unchanged prefix and trailing space");
        var h=new History();h.Register("doc",seed.Length+1,seed+" ",p);
        string end="Tôi đang học. l";
        var plan=h.Plan("doc",end.Length,end,1,History.Tick());
        check(plan!=null&&plan.Patch.To=="đnag học. "&&plan.Changes[0].Group=="AI","Undo AI patch by L");
        h.Clear();h.Push("a",0,"",new Correction(0,"Tôi đang học","Tôi đang học.","AI"),100);
        var punct=h.Plan("a",13,"Tôi đang học.",0,101);
        check(punct!=null&&punct.Patch.To=="Tôi đang học","Undo accepted punctuation");
        for(int k=0;k<3;k++){
            var o=Setup(k);var m=new Mock();
            using(var c=new AiClient(m)){
                c.Reset(o);
                var reply=c.Check(o,seed,CancellationToken.None).Result;
                var body=(Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(m.Body);
                check(reply.Text==m.Answer&&reply.Error==null&&m.Calls==1&&m.Address==AiOptions.Urls[k]&&m.Auth=="Bearer "+o.Key&&
                      !m.Body.Contains(o.Key)&&!m.Address.Contains(o.Key)&&(string)body["model"]==o.Model&&body.ContainsKey("response_format")&&
                      (k!=1||((bool)body["store"]==false&&body.ContainsKey("max_completion_tokens"))),"Mock transport "+o.Name);
                check(c.Check(o,seed,CancellationToken.None).Result.Cached&&m.Calls==1,"Cache "+o.Name);
                c.Purge();
                c.Check(o,seed,CancellationToken.None).Wait();
                check(m.Calls==2,"Purge "+o.Name);
                c.Reset(null);
                check(c.Check(o,seed,CancellationToken.None).Result.Error!=null&&m.Calls==2,"Inactive "+o.Name);
            }
        }
        foreach(int code in new[]{400,401,403,404,429,503,-1}){
            var m=new Mock{Code=code};var o=Setup(1);
            using(var c=new AiClient(m)){
                c.Reset(o);
                var r=c.Check(o,seed,CancellationToken.None).Result;
                var again=c.Check(o,seed,CancellationToken.None).Result;
                check(!String.IsNullOrEmpty(r.Error)&&r.Error==again.Error&&r.Text==null&&!r.Error.Contains(o.Key)&&m.Calls==1,"Error and cooldown "+code);
            }
        }
        foreach(var m in new[]{new Mock{Answer="Tôi đang học 5."},new Mock{Answer=" "},new Mock{Answer="https://example.org"},new Mock{Raw="bad json"},new Mock{Finish="length"}}){
            var o=Setup(0);
            using(var c=new AiClient(m)){
                c.Reset(o);check(c.Check(o,seed,CancellationToken.None).Result.Error!=null,"Reject invalid result");
            }
        }
        var model=Setup(0);
        var handler=new Mock{Delay=500};
        using(var c=new AiClient(handler)){
            c.Reset(model);
            using(var ct=new CancellationTokenSource()){
                var task=c.Check(model,seed,ct.Token);
                ct.Cancel();
                try{task.GetAwaiter().GetResult();}catch(OperationCanceledException){}
                check(task.IsCanceled,"Cancel outdated request");
            }
            c.TimeoutMs=40;
            var late=c.Check(model,seed,CancellationToken.None).Result;
            check(late.Text==null&&late.Error!=null,"Timeout keeps source");
        }
        var limiter=new Mock();
        using(var c=new AiClient(limiter)){
            c.Reset(model);
            var rejected=c.Check(model,"OTP 123456",CancellationToken.None).Result;
            check(limiter.Calls==0&&rejected.Error!=null,"No sensitive request issued");
            for(int i=0;i<13;i++)c.Check(model,seed,CancellationToken.None,true).Wait();
            check(limiter.Calls==12&&c.Requests==12,"12 request limit");
        }
        var dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        var path=Path.Combine(dir,"ai.bin");
        try{
            model.Remember=false;
            model.Save(Path.Combine(dir,"not-created","new.bin"));
            check(true,"Session mode with no profile folder");
            model.Remember=true;model.Save(path);
            var saved=AiOptions.Load(path);
            check(saved.Key==model.Key&&!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains(model.Key),"DPAPI current user encrypt and reopen");
            model.Remember=false;model.Save(path);
            check(!File.Exists(path),"Session only clears encrypted file");
        }catch(Exception ex){check(false,"DPAPI "+ex.GetType().Name+" "+ex.Message);}
        finally{if(File.Exists(path))File.Delete(path);}
        string old=Path.Combine(dir,"ho-so-1.1.tsv"),file=Path.Combine(dir,"ho-so-2.0.tsv");
        try{
            File.WriteAllText(old,"VietDung-1.1\r\nrule\tthik\tthích\r\n",Encoding.UTF8);
            var migrated=new Settings{FilePath=file};migrated.Load();migrated.Save();
            check(migrated.Custom.Count==1&&migrated.Custom[0].To=="thích"&&File.ReadAllText(old).StartsWith("VietDung-1.1")&&!File.ReadAllText(file).Contains(model.Key),"Separate profile migration");
        }finally{File.Delete(file);File.Delete(old);Directory.Delete(dir);}
        var sw=new Stopwatch();long[] samples=new long[12000];int ok=0;
        for(int i=0;i<samples.Length;i++){
            sw.Restart();
            var got=engine.Tail(i%2==0?"hôm nay tôi đnag ":"tôi đang học khôgn ");
            sw.Stop();
            samples[i]=sw.ElapsedTicks;
            if(got!=null)ok++;
        }
        Array.Sort(samples);
        check(ok==samples.Length,"12k local corrections");
        Console.WriteLine("Dictionary tail only, microseconds P50 {0:F1} P95 {1:F1} P99 {2:F1}",samples[6000]*1e6/Stopwatch.Frequency,samples[11400]*1e6/Stopwatch.Frequency,samples[11880]*1e6/Stopwatch.Frequency);
    }
}

namespace VietDung {
public sealed partial class Live {
    // Independent native-control test. Never resolves the desktop's focused element.
    // The caller supplies the exact child it created and no other process is accepted.
    internal void ExerciseTestControl(IntPtr field,Action<bool,string> check){
        int pid;
        GetWindowThreadProcessId(field,out pid);
        if(pid!=TestOnlyProcess||pid<=0)throw new InvalidOperationException("Wrong test field");
        Func<bool> own=delegate{int owner;GetWindowThreadProcessId(field,out owner);return owner==pid;};
        int caret;string old=Native.Read(field,out caret);
        string input="vườn hồng đpẹ trong ảnh này ";
        var fake=new AiTests.Mock{Answer="Vườn Hồng đẹp trong ảnh này.",Delay=60};
        var config=new AiOptions{Key="test-only-no-network",OnlyAi=true};
        using(var api=new AiClient(fake)){
            api.Reset(config);
            try{
                check(Native.Replace(field,caret,new Correction(0,old,input,"AI"),own),"Write only to test control");
                string capture=Native.Read(field,out caret);
                string query=AiText.Sentence(capture,Rules);
                var answer=api.Check(config,query,CancellationToken.None).Result;
                int at;string snapshot=Native.Read(field,out at);
                var accepted=AiText.AutoText(query,answer.Text);
                var change=AiText.Patch(query,accepted," ");
                check(Matches("self",caret,capture,"self",at,snapshot)&&AiText.Minor(query,accepted)&&Native.Replace(field,at,change,own),"Native mock answer");
                trail.Register("self",caret,capture,change);
                string value=Native.Read(field,out at);
                check(value=="Vườn Hồng đẹp trong ảnh này ","Native after AI ["+value+"]");
                check(Correct("self",value,at,true,false,c=>Native.Replace(field,at,c,own))&&Native.Read(field,out caret)==input,"Native AI undo");
                api.Purge();
                var pending=api.Check(config,query,CancellationToken.None);
                Native.Replace(field,caret,new Correction(0,"","Gõ tiếp",""),own);
                var late=pending.Result;
                value=Native.Read(field,out at);
                check(late.Text!=null&&!Matches("self",caret,capture,"self",at,value)&&!Native.Replace(field,caret,change,own)&&value==input+"Gõ tiếp","Reject late edit in native process");
            }finally{
                string value=Native.Read(field,out caret);
                if(value!=null)Native.Replace(field,caret,new Correction(0,value,old,""),own);
            }
        }
    }
    internal void ExerciseRealField(IntPtr w,IntPtr field,Action<bool,string> check){
        var mock=new AiTests.Mock{Answer="Tôi đang suy nghĩ.",Delay=55};
        using(var api=new AiClient(mock)){
            Client=api;
            AI=new AiOptions{Outside=true,Apps="Test",Key="test-only-no-network"};
            Client.Reset(AI);Epoch=1;
            int n;string old=Native.Read(field,out n);
            const string sentence="Tôi đang suy nghỉ. ";
            string message="";
            AiStatus=s=>message=s;
            Func<bool> safe=delegate{return Native.Focus()==field&&GetForegroundWindow()==w;};
            if(!safe()){check(false,"Focus test field");return;}
            if(!Native.Replace(field,n,new Correction(0,old,sentence,"AI"),safe)){check(false,"Set test phrase");return;}
            try{
                uint last=Last();
                Stopwatch timer=Stopwatch.StartNew();
                PlanAi(w,field);if(job!=null)PumpAi(job.Due);
                for(int i=0;i<680&&job!=null;i++){Thread.Sleep(15);PumpAi(History.Tick());}
                string change=Native.Read(field,out n);
                Console.WriteLine("Mock calls "+mock.Calls+" elapsed "+timer.ElapsedMilliseconds+" still focused? "+safe()+" last input same? "+(Last()==last)+" busy? "+Busy()+" result ["+message+"]");
                check(mock.Calls==1&&change=="Tôi đang suy nghĩ. "&&message.Length>0,"AI round trip via Win32 with fake response ["+change+"]");
                if(change!=sentence){
                    bool applied=Correct("bad id",change,n,true,false,c=>false);
                    check(!applied,"No cross-field undo");
                    Attempt(w,field,Last(),true,false);
                    check(Native.Read(field,out n)==sentence,"Ctrl Alt Z undo pathway");
                }
                Client.Purge();mock.Delay=140;
                PlanAi(w,field);if(job!=null)PumpAi(job.Due);
                Thread.Sleep(20);
                Native.Read(field,out n);Native.Replace(field,n,new Correction(0,"","Tôi gõ tiếp.",""),safe);
                for(int i=0;i<680&&job!=null;i++){Thread.Sleep(15);PumpAi(History.Tick());}
                check(Native.Read(field,out n)==sentence+"Tôi gõ tiếp."&&mock.Calls==2,"Late response leaves newly typed text alone");
            }finally{
                DropAi();
                string value=Native.Read(field,out n);
                if(value!=null)Native.Replace(field,n,new Correction(0,value,old,""),safe);
                AI=null;Client=null;AiStatus=null;
            }
        }
    }
}
}
