using System;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
namespace VietDung {
public sealed partial class Live {
    internal AiClient Client;
    internal volatile AiOptions AI;
    internal int Epoch;
    internal Action<string> AiStatus;
    sealed class Job {
        internal IntPtr Window,Field;
        internal int Due,Epoch,Caret;
        internal string Id,Before,Phrase,End;
        internal uint Stamp;
        internal Engine Engine;
        internal AiOptions Config;
        internal Task<AiResult> Task;
        internal CancellationTokenSource Cancel;
    }
    Job job;
    delegate bool Inspect(string id,string text,int caret,Func<Correction,bool> replace);
    Inspect probe;
    void DropAi(){
        var j=job;job=null;
        if(j==null||j.Cancel==null)return;
        if(!j.Task.IsCompleted){
            ThreadPool.QueueUserWorkItem(delegate{try{j.Cancel.Cancel();}catch{}finally{j.Cancel.Dispose();}});
        }else j.Cancel.Dispose();
    }
    void PlanAi(IntPtr w,IntPtr field){
        var config=AI;
        if(config==null||!config.Outside||Client==null||w==IntPtr.Zero||!Active)return;
        int pid;GetWindowThreadProcessId(w,out pid);
        if(pid<=0||pid==self)return;
        using(var p=Process.GetProcessById(pid)){
            string name=p.ProcessName;
            if(!config.Allowed(name)||Editors.IsMatch(name)||!AllowApp(name))return;
        }
        job=new Job{Config=config,Engine=Rules,Window=w,Field=field,Epoch=Epoch,Due=unchecked(History.Tick()+config.Wait)};
    }
    internal static bool Matches(string oldId,int oldCaret,string before,string id,int caret,string text){
        return oldId==id&&oldCaret==caret&&before==text;
    }
    bool ReadJob(Job j,Inspect visit){
        probe=visit;
        try{return Attempt(j.Window,j.Field,j.Stamp,false,false);}
        finally{probe=null;}
    }
    // Windows also advances the last-input stamp when the pointer moves.
    // Revalidate the full snapshot only where the caret has an absolute position.
    bool RefreshSnapshot(Job j){
        uint stamp=Last();
        if(stamp==0||j.Caret<0||!Active||Epoch!=j.Epoch||j.Engine!=Rules||j.Config!=AI)return false;
        j.Stamp=stamp;
        return ReadJob(j,delegate(string id,string text,int caret,Func<Correction,bool> replace){
            return Matches(j.Id,j.Caret,j.Before,id,caret,text);
        })&&Last()==j.Stamp;
    }
    void PumpAi(int now){
        Job j=job;
        if(!Active||AI!=j.Config||j.Engine!=Rules||Epoch!=j.Epoch||j.Window!=GetForegroundWindow()||Busy()||Native.Focus()!=j.Field){
            DropAi();return;
        }
        if(j.Task==null){
            if(unchecked(now-j.Due)<0||Down(32))return;
            j.Stamp=Last();
            if(j.Stamp==0||!ReadJob(j,delegate(string id,string text,int caret,Func<Correction,bool> replace){
                if(!text.EndsWith(" ")&&!text.EndsWith("\u00a0"))return false;
                string phrase=AiText.Sentence(text,j.Engine,j.Config.OnlyAi);
                if(phrase==null||text!=text.Normalize())return false;
                string tail=text.Substring(text.TrimEnd(' ','\u00a0').Length);
                if(tail.Length>4||!text.EndsWith(phrase+tail,StringComparison.Ordinal))return false;
                j.Id=id;j.Caret=caret;j.Before=text;j.Phrase=phrase;j.End=tail;return true;
            })||!Active||Epoch!=j.Epoch||(Last()!=j.Stamp&&!RefreshSnapshot(j))){DropAi();return;}
            j.Cancel=new CancellationTokenSource();
            var token=j.Cancel.Token;
            j.Task=Task.Run(async delegate{
                token.ThrowIfCancellationRequested();
                if(!Active||Epoch!=j.Epoch||AI!=j.Config||Rules!=j.Engine)return AiResult.Fail("Đã hủy.");
                return await Client.Check(j.Config,j.Phrase,token).ConfigureAwait(false);
            },token);
            return;
        }
        if(!j.Task.IsCompleted){
            if(Last()!=j.Stamp&&j.Caret<0)DropAi();
            return;
        }
        try{
            if(j.Task.IsCanceled||j.Task.IsFaulted)return;
            var answer=j.Task.Result;
            if(answer.Error!=null){if(AiStatus!=null)AiStatus(answer.Error);return;}
            if(answer.Text==j.Phrase){if(AiStatus!=null)AiStatus("AI giữ nguyên câu  ·  "+answer.Timing);return;}
            string accepted=AiText.AutoText(j.Phrase,answer.Text);
            if(accepted==null||!AiText.CanSend(accepted,j.Engine)){
                if(AiStatus!=null)AiStatus("AI có gợi ý cần duyệt. Dùng Ctrl + Enter trong ô Viết Đúng để xem.");
                return;
            }
            if(Last()!=j.Stamp&&!RefreshSnapshot(j))return;
            ReadJob(j,delegate(string id,string text,int caret,Func<Correction,bool> replace){
                if(!Matches(j.Id,j.Caret,j.Before,id,caret,text)||Last()!=j.Stamp||!Active||Epoch!=j.Epoch)return false;
                var patch=AiText.Patch(j.Phrase,accepted,j.End);
                if(!replace(patch))return false;
                trail.Register(id,caret,text,patch);
                learner.Clear();
                if(AiStatus!=null)AiStatus(j.Config.Name+" đã sửa câu  ·  "+answer.Timing);
                if(Changed!=null)Changed();
                return true;
            });
        }finally{DropAi();}
    }
}
}
