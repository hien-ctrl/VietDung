using System;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Linq;
using System.Text.RegularExpressions;

namespace VietDung {
public sealed partial class Live {
    public volatile Engine Rules;
    public volatile bool Active,Word=true,Browser=true,Others=true,Chat=true,UseL=true,Stop;
    public Action Changed;
    public Action<string> Report;
    public int TestOnlyProcess;
    readonly int self=Process.GetCurrentProcess().Id;
    volatile bool undo;
    readonly History trail=new History();
    readonly Learner learner=new Learner();
    public Action<string,string,int> Observe;
    public volatile int Remaining,Pending;
    public void RequestUndo(){if(Active)undo=true;}
    public void Start(){
        var thread=new Thread(Watch);
        thread.IsBackground=true;
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref LastInput input);
    [StructLayout(LayoutKind.Sequential)]struct LastInput{public uint size,time;}
    static uint Last(){
        var t=new LastInput{size=8};return GetLastInputInfo(ref t)?t.time:0;
    }
    static bool Down(int k){return (GetAsyncKeyState(k)&0x8000)!=0;}
    static bool Busy(){return Down(0x10)||Down(0x11)||Down(0x12)||Down(0x5b)||Down(0x5c)||Down(1)||Down(2);}
    void Watch(){
        bool prev=false,wasL=false;
        int due=0;IntPtr target=IntPtr.Zero,field=IntPtr.Zero;
        while(!Stop){
            try{
                if(!Active){trail.Clear();ResetSampling();undo=false;Pending=Remaining=0;target=IntPtr.Zero;Thread.Sleep(75);prev=Down(32);continue;}
                int now=History.Tick();
                if(sampledRules!=Rules){ResetSampling();sampledRules=Rules;}
                learner.Expire(now);
                int checkTime=target!=IntPtr.Zero?unchecked(due-450):now;
                Pending=trail.Count(checkTime);Remaining=trail.Left(checkTime);
                bool space=Down(32),letter=UseL&&Pending>0&&Down(0x4C);
                bool trigger=space&&!prev;
                if(letter&&!wasL&&!Busy()){
                    lPressedAt=now;
                    target=GetForegroundWindow();field=Native.Focus();due=unchecked(now+450);
                }
                prev=space;wasL=letter;
                if(target!=IntPtr.Zero&&(target!=GetForegroundWindow()||Native.Focus()!=field||Busy()||!UseL||trigger||undo))target=IntPtr.Zero;
                bool byL=target!=IntPtr.Zero&&unchecked(now-due)>=0&&!letter;
                bool back=undo||byL;
                if(back||trigger){
                    undo=false;target=IntPtr.Zero;
                    IntPtr w=GetForegroundWindow();
                    if(back&&!byL)for(int i=0;i<65&&(Busy()||Down(90));i++)Thread.Sleep(12);
                    IntPtr initial=Native.Focus();
                    if(w==IntPtr.Zero||Busy()||!Active)continue;
                    if(sampleWindow!=w||sampleField!=initial)learner.Clear();
                    sampleWindow=w;sampleField=initial;
                    Thread.Sleep(back?10:28);
                    uint stamp=Last();
                    bool handled=false;
                    if(stamp!=0&&GetForegroundWindow()==w&&!Busy()&&Active&&Native.Focus()==initial)
                        handled=Attempt(w,initial,stamp,back,byL);
                    sampleStamp=Last();samplePhase=0;
                    // A slow control may publish the new text just after the Space event.
                    // Try one read-only sample once it settles, never a second replacement.
                    if(!back&&!handled&&Rules.Learn&&sampleStamp==stamp){
                        samplePhase=1;sampleDue=unchecked(History.Tick()+190);
                    }
                }else if(target==IntPtr.Zero)PollEdits(now);
            }catch(Exception ex){samplePhase=0;Log(ex.GetType().Name);}
            Thread.Sleep(12);
        }
        trail.Clear();learner.Clear();
    }
    void Log(string text){if(Report!=null)Report(text);}
    static readonly Regex Blocked=new Regex(@"^(?:windowsterminal|conhost|openconsole|cmd|powershell|pwsh|putty|mstsc|keepass.*|bitwarden.*|1password.*|lastpass.*|credentialuibroker|logonui|secure.*|consent|taskmgr|explorer|searchhost|wezterm.*|mintty|regedit|winlogon|runas|mmc)$",RegexOptions.IgnoreCase);
    static readonly Regex Browsers=new Regex(@"^(?:chrome|msedge|firefox|brave|opera|coccoc|vivaldi|msedgewebview2)$",RegexOptions.IgnoreCase);
    static readonly Regex Messengers=new Regex(@"^(?:zalo|zaloapp|zalopc|messenger|facebookmessenger|messenger desktop|messengerdesktop|fbs_messenger)$",RegexOptions.IgnoreCase);
    static readonly Regex Editors=new Regex(@"^(?:code|code - insiders|devenv|sublime_text|idea64|pycharm64|cursor|notepad\+\+|eclipse|rider64|arduino ide|webstorm64|clion64|vim|gvim)$",RegexOptions.IgnoreCase);
    public bool AllowApp(string p){
        if(Blocked.IsMatch(p)||Rules.ExcludedApp(p)||(Rules.ProtectCode&&Editors.IsMatch(p)))return false;
        return p.Equals("winword",StringComparison.OrdinalIgnoreCase)?Word:Browsers.IsMatch(p)?Browser:Messengers.IsMatch(p)?Chat:Others;
    }
    internal static string Before(TextPattern p){bool selected;return Before(p,false,out selected);}
    internal static string Before(TextPattern p,bool learning,out bool selected){
        selected=false;
        var selection=p.GetSelection();
        if(selection==null||selection.Length!=1)return null;
        var r=selection[0];
        selected=r.CompareEndpoints(TextPatternRangeEndpoint.Start,r,TextPatternRangeEndpoint.End)!=0;
        if(selected&&(!learning||!Learner.PossibleSelection(r.GetText(34))))return null;
        r.MoveEndpointByUnit(TextPatternRangeEndpoint.Start,TextUnit.Character,learning?-104:-220);
        if(object.Equals(true,r.GetAttributeValue(TextPattern.IsReadOnlyAttribute)))return null;
        string text=r.GetText(300);
        return text!=null&&text.Length<300?text:null;
    }
    int lPressedAt;
    internal bool Correct(string id,string text,int caret,bool back,bool byL,Func<Correction,bool> replace){
        if(text==null||text.Length==0)return false;
        int now=History.Tick();
        if(back){
            int letters=byL?History.Letters(text):0;
            if(byL&&letters==0)return false;
            var action=trail.Plan(id,caret,text,letters,byL&&lPressedAt!=0?lPressedAt:now);
            if(action==null||!replace(action.Patch))return false;
            trail.Commit(action);learner.Clear();
            foreach(var c in action.Changes)if(Observe!=null)Observe(c.From,c.To,2);
            Log("undo");return true;
        }
        var rule=learner.See(Rules,id,text,caret,now);
        if(rule!=null&&Observe!=null)Observe(rule.From,rule.To,0);
        var fix=Rules.Tail(text);
        if(fix==null||!replace(fix))return false;
        trail.Register(id,caret,text,fix);
        learner.AfterAutomaticEdit(caret,fix);
        if(Changed!=null)Changed();
        if(Observe!=null){var r=fix.Plain();Observe(r.From,r.To,1);}
        Log("corrected");return true;
    }
    [DllImport("oleacc.dll")]static extern int AccessibleObjectFromWindow(IntPtr w,uint id,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out object result);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder name,int n);
    bool? WordChange(IntPtr pane,string id,bool back,bool byL,Func<bool> same){
        var type=new StringBuilder(100);GetClassName(pane,type,100);
        if(type.ToString()!="_WwG")return null;
        object obj=null;bool started=false;
        try{
            var iid=new Guid("00020400-0000-0000-C000-000000000046");
            if(AccessibleObjectFromWindow(pane,0xFFFFFFF0,ref iid,out obj)!=0||obj==null)return null;
            dynamic window=obj;
            dynamic sel=window.Selection;
            int from=sel.Start,pos=sel.End;
            bool selected=from!=pos;
            if(pos<1||window.Document.ReadOnly)return false;
            if(selected&&(!sampling||pos-from>33||!Learner.PossibleSelection((string)sel.Text)))return false;
            if(!selected&&sel.Type!=1)return false;
            dynamic range=sel.Range.Duplicate;
            int first=Math.Max(0,pos-(sampling?104:220));
            range.SetRange(first,pos);
            string value=(string)range.Text;
            if(value==null||value.Length!=pos-first)return null;
            string key=id+"word/"+(int)range.StoryType;
            if(sampling)return same()&&LearnSample(key,value,pos,selected);
            Func<Correction,bool> apply=delegate(Correction patch){
                if(!same()||sel.Start!=pos||sel.End!=pos)return false;
                range.SetRange(pos-patch.From.Length,pos);
                if((string)range.Text!=patch.From||!same())return false;
                int start=pos-patch.From.Length;
                started=true;
                range.Text=patch.To;
                sel.SetRange(start+patch.To.Length,start+patch.To.Length);return true;
            };
            return Correct(key,value,pos,back,byL,apply);
        }catch{if(started)return false;return null;}
        finally{if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
    }
    bool Attempt(IntPtr w,IntPtr edit,uint stamp,bool back,bool byL){
        int pid;GetWindowThreadProcessId(w,out pid);
        if(pid<=0||pid==self||(TestOnlyProcess>0&&TestOnlyProcess!=pid))return false;
        string process;using(var ps=Process.GetProcessById(pid))process=ps.ProcessName;
        if(!AllowApp(process))return false;
        if(sampling&&!Rules.Learn)return false;
        Func<bool> same=delegate{return Active&&GetForegroundWindow()==w&&Native.Focus()==edit&&!Busy()&&Last()==stamp;};
        if(!same())return false;
        string key=pid+"/"+w+"/"+edit+"/";
        if(Native.IsEdit(edit)){
            int owner;GetWindowThreadProcessId(edit,out owner);
            if(owner!=pid)return false;
            int caret;
            bool selected;
            string text=Native.Read(edit,out caret,sampling,out selected);
            if(sampling)return same()&&LearnSample(key,text,caret,selected);
            return same()&&Correct(key,text,caret,back,byL,c=>Native.Replace(edit,caret,c,same));
        }
        if(process.Equals("WINWORD",StringComparison.OrdinalIgnoreCase)){
            var result=WordChange(edit,key,back,byL,same);
            if(result.HasValue)return result.Value;
        }
        var el=AutomationElement.FocusedElement;
        if(el==null||el.Current.IsPassword||!el.Current.IsEnabled||el.Current.ProcessId!=pid||!el.Current.HasKeyboardFocus)return false;
        var kind=el.Current.ControlType;
        bool web=Browsers.IsMatch(process)||Messengers.IsMatch(process);
        if(kind!=ControlType.Edit&&kind!=ControlType.Document&&!(web&&(kind==ControlType.Custom||kind==ControlType.Group||kind==ControlType.Pane)))return false;
        if(Regex.IsMatch(el.Current.AutomationId+" "+el.Current.ClassName,@"(?i)addressbar|omnibox|urlbar|password|passwd|securitycode|one.time.code|secret|creditcard|cvv|access.token|pincode|otpfield|sign.in|username|loginfield|searchbox"))return false;
        if(web&&Regex.IsMatch(el.Current.AutomationId,@"(?i)address|search|username|login|payment|token|otp|email"))return false;
        object obj;
        bool editable=el.TryGetCurrentPattern(ValuePattern.Pattern,out obj);
        if(editable&&((ValuePattern)obj).Current.IsReadOnly)return false;
        if(!el.TryGetCurrentPattern(TextPattern.Pattern,out obj))return false;
        var pattern=(TextPattern)obj;
        if(!editable&&kind!=ControlType.Edit){
            var sel=pattern.GetSelection();
            if(sel.Length!=1||!object.Equals(false,sel[0].GetAttributeValue(TextPattern.IsReadOnlyAttribute)))return false;
        }
        bool selection;
        string before=Before(pattern,sampling,out selection);
        string id=key+String.Join("-",el.GetRuntimeId());
        if(!same())return false;
        if(sampling)return LearnSample(id,before,-1,selection);
        return Correct(id,before,-1,back,byL,delegate(Correction c){
            if(c.From.Length>160||c.From!=c.From.Normalize()||c.From.Any(ch=>char.IsControl(ch)||char.IsSurrogate(ch)))return false;
            if(!same()||!Automation.Compare(el,AutomationElement.FocusedElement)||el.Current.IsPassword||before!=Before(pattern)||!same())return false;
            return Replace(c,w,stamp);
        });
    }
    [StructLayout(LayoutKind.Sequential)]struct Input {public uint type;public InputUnion u;}
    [StructLayout(LayoutKind.Explicit)]struct InputUnion {
        [FieldOffset(0)]public Keyboard k;
        [FieldOffset(0)]public Mouse m;
    }
    [StructLayout(LayoutKind.Sequential)]struct Mouse{public int x,y;public uint data,flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Sequential)]struct Keyboard{public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
    [DllImport("user32.dll",SetLastError=true)]static extern uint SendInput(uint n,Input[] inputs,int size);
    static Input Key(ushort vk,ushort c,uint flags){
        var i=new Input();i.type=1;i.u.k.vk=vk;i.u.k.scan=c;i.u.k.flags=flags;return i;
    }
    // Single batch, with no clipboard or text log. Never send to a stale window.
    bool Replace(Correction fix,IntPtr w,uint stamp){
        var list=new System.Collections.Generic.List<Input>();
        list.Add(Key(16,0,0));
        for(int i=0;i<fix.From.Length;i++){
            list.Add(Key(37,0,1));list.Add(Key(37,0,3));
        }
        list.Add(Key(16,0,2));
        foreach(char c in fix.To){list.Add(Key(0,c,4));list.Add(Key(0,c,6));}
        var keys=list.ToArray();
        if(!Active||Busy()||Last()!=stamp||w!=GetForegroundWindow())return false;
        return SendInput((uint)keys.Length,keys,Marshal.SizeOf(typeof(Input)))==keys.Length;
    }
}
}
