using System;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using Win=System.Windows.Forms;
using VietDung;
class Test {
    static int fails;
    static void Check(bool ok,string label){Console.WriteLine((ok?" OK ":"FAIL ")+label);if(!ok)fails++;}
    static void Pair(Engine e,string input,string output){
        int n;string got=e.Rewrite(input,out n);
        Check(got==output,input+" => "+got);
    }
    [STAThread] public static int Main(string[] args){
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        Settings s=new Settings();
        Engine e=new Engine(s);
        if(args.Length==0){
            Console.WriteLine("Total "+Engine.Total+" / active "+e.Count);
            Pair(e,"Mình đnag học lập trình, sữa lỗi chính tã.","Mình đang học lập trình, sửa lỗi chính tả.");
            Pair(e,"Tôi muốn sữa lổi chính tã và sắp sếp tài liệu.","Tôi muốn sửa lỗi chính tả và sắp xếp tài liệu.");
            Pair(e,"Xin chào! Tôi nghỉ học để suy nghỉ.","Xin chào! Tôi nghỉ học để suy nghĩ.");
            Pair(e,"Sử lý dử liệu, hổ trợ sữa chữa, xuất xắc!","Xử lý dữ liệu, hỗ trợ sửa chữa, xuất sắc!");
            Pair(e,"SAI XÓT. Trân thành cãm ơn.","SAI SÓT. Chân thành cảm ơn.");
            Pair(e,"Tôi đnag, khôgn, khôg, đươc, sử dụng, vẩn.","Tôi đang, không, không, được, sử dụng, vẩn.");
            Pair(e,"Đây là ví dụ về tiếng Việt. Dù đi học hay nghỉ học, tôi vẫn suy nghĩ.","Đây là ví dụ về tiếng Việt. Dù đi học hay nghỉ học, tôi vẫn suy nghĩ.");
            Pair(e,"https://demo.vn/đnag info@khôgn.vn #đnag đnag_123 foo.pyhon","https://demo.vn/đnag info@khôgn.vn #đnag đnag_123 foo.pyhon");
            Pair(new Engine(new Settings{Shortcuts=false}),"đc kh ko bn cx mn","đc kh ko bn cx mn");
            Pair(e,"SẮP SẾP\r\nxãy ra… 😊","SẮP XẾP\r\nxảy ra… 😊");
            Check(e.Tail("xin chào, tôi đnag ")!=null&&e.Tail("đnag")==null,"Space only");
            Check(e.Tail("có hổ trợ! ").To=="hỗ trợ! ","Keep punctuation");
            Check(e.Tail("sai xót ").From=="xót ","Minimal edit");
            s.Shortcuts=s.Accents=true;s.Custom.Add(new Rule("spkt","Đại học Sư phạm","Từ điển riêng"));e=new Engine(s);
            Pair(e,"Hom nay toi dang hoc tieng viet","Hôm nay tôi đang học tiếng Việt");
            Pair(e,"đc kh ko bn cx mn KH","được không không bạn cũng mọi người KH");
            Pair(e,"spkt","Đại học Sư phạm");
            Check(Engine.Builtins.All(r=>Engine.Valid(r.From,r.To)),"Rules valid");
            int mismatched=0;
            var all=new Engine(new Settings{Shortcuts=true,Accents=true});
            foreach(var rule in Engine.Builtins){
                var r=all.Find(rule.From);
                if(r==null||r.To!=rule.To){if(mismatched<10)Console.WriteLine("Mismatch: "+rule.From+" -> "+rule.To);mismatched++;}
            }
            Check(mismatched==0,"Check all rules: "+mismatched+" mismatches");
            Pair(e,"Sữa tươi, tôi có thẻ sinh viên và một cốc sữa.","Sữa tươi, tôi có thẻ sinh viên và một cốc sữa.");
            Pair(e,"Tôi khônng biết lập trình Pyhton.","Tôi không biết lập trình Python.");
            Pair(e,"Tôi đnag dùng \x60var đnag = true\x60.","Tôi đang dùng \x60var đnag = true\x60.");
            Pair(e,"toi dang hoc","tôi đang học");
            Pair(e,"Tôi muốn uống sửa. Tôi đang sữa xe. Sửa tươi và sữa lỗi.","Tôi muốn uống sữa. Tôi đang sửa xe. Sữa tươi và sửa lỗi.");
            Pair(e,"Tôi nghỉ bạn nói đúng. Tôi được nghĩ học. Suy nghỉ kỹ.","Tôi nghĩ bạn nói đúng. Tôi được nghỉ học. Suy nghĩ kỹ.");
            Pair(e,"Tôi uống sữa chua và sửa bài khi nghỉ hè.","Tôi uống sữa chua và sửa bài khi nghỉ hè.");
            Pair(e,"đc kh mik đnag khôgn","được không mình đang không");
            Pair(e,"Teh studnet recieved a mesage from thier freind.","The student received a message from their friend.");
            Pair(e,"const teh = 'đnag';\nfoo_bar = \"teh\";\nhttps://a.vn/teh","const teh = 'đnag';\nfoo_bar = \"teh\";\nhttps://a.vn/teh");
            var skip=new Settings{English=false,Accents=false};skip.Exceptions.Add("Mik");skip.Apps.Add("chrome");
            Pair(new Engine(skip),"teh mik toi dang hoc","teh mik toi dang hoc");
            var route=new Live{Rules=new Engine(skip)};
            Check(!route.AllowApp("Chrome")&&!route.AllowApp("Code")&&route.AllowApp("WINWORD")&&route.AllowApp("Zalo")&&route.AllowApp("Messenger"),"Application filter");
            route.Chat=false;Check(!route.AllowApp("Zalo")&&!route.AllowApp("Messenger"),"Chat toggle");
            var hist=new History();hist.Push("a",0,"",new Correction(0,"đc","được",""),1000);
            hist.Push("a",5,"được ",new Correction(5,"kh","không",""),2000);
            string phrase="được không l";
            var step=hist.Plan("a",phrase.Length,phrase,1,3000);
            Check(step!=null&&step.Patch.To=="kh ","One L");
            Check(hist.Plan("b",phrase.Length,phrase,1,3000)==null,"Reject wrong field");
            Check(hist.Plan("a",phrase.Length,phrase,2,3000)==null,"Reject wrong letter count");
            var both=hist.Plan("a",phrase.Length+1,phrase+"l",2,3000);
            Check(both!=null&&both.Patch.To=="đc kh ","Double L");
            hist.Commit(step);
            string next="được kh l";
            step=hist.Plan("a",next.Length,next,1,3500);
            Check(step!=null&&step.Patch.To=="đc kh ","Second L preserves right side");
            Check(hist.Plan("a",next.Length,next,1,16001)==null,"Expiry at 15 seconds");
            Check(History.Letters("đang làm")==0&&History.Letters("hello l")==1&&History.Letters("normal")==0,"Literal letter safety");
            var learn=new Learner();var state=new Settings();
            for(int k=0;k<3;k++){
                learn.Clear();learn.See(e,"a","sinh viêen ",11,100);
                var pair=learn.See(e,"a","sinh viên ",10,200);
                if(pair!=null)state.Observe(pair.From,pair.To,0);
                Check(state.Stats.Count==1&&state.Stats[0].Ready==(k==2),"Learning threshold "+(k+1));
            }
            state.Add("viêen","viên");Pair(new Engine(state),"viêen","viên");
            for(int j=0;j<3;j++)state.Observe("đnag","đang",2);
            Check(state.Stats[0].Ready&&state.Stats[0].Refusal,"Repeated undo suggests protecting original");
            Pair(e,"Chúng tôi nghỉ đến thứ hai. Nghỉ xong rồi làm tiếp.","Chúng tôi nghỉ đến thứ hai. Nghỉ xong rồi làm tiếp.");
            Pair(e,"Tôi suy nghĩ, tôi nghỉ ngơi. Tôi uống sữa, tôi sửa xe.","Tôi suy nghĩ, tôi nghỉ ngơi. Tôi uống sữa, tôi sửa xe.");
            var replay=new Live{Rules=new Engine(new Settings()),Active=true};
            string typed="";int actions=0;
            foreach(var w in new[]{"toi ","dang ","hoc ","đc ","kh ","mik "}){
                typed+=w;
                replay.Correct("box",typed,typed.Length,false,false,c=>{
                    typed=typed.Substring(0,typed.Length-c.From.Length)+c.To;actions++;return true;
                });
            }
            Check(typed=="tôi đang học được không mình ","Live progressive ["+typed+"]");
            foreach(var want in new[]{"tôi đang học được không mik ","tôi đang học được kh mik ","tôi đang học đc kh mik "}){
                typed+="l";
                replay.Correct("box",typed,typed.Length,true,true,c=>{typed=typed.Substring(0,typed.Length-c.From.Length)+c.To;return true;});
                Check(typed==want,"Undo preserving suffix ["+typed+"]");
            }
            var replayOff=new Live{Rules=new Engine(new Settings{Learn=false}),Active=true};int events=0;
            replayOff.Observe=delegate{events++;};
            replayOff.Correct("b","viêen ",6,false,false,c=>false);replayOff.Correct("b","viên ",5,false,false,c=>false);
            Check(events==0,"Manual learning opt-out");
            var probe=new Learner();probe.See(e,"a","viêen ",6,0);
            Check(probe.See(e,"b","viên ",5,20)==null,"No learning across fields");
            probe.Clear();probe.See(e,"a","viêen ",6,0);
            Check(probe.See(e,"a","viên ",5,21000)==null,"Learning expires");
            hist.Clear();hist.Push("a",0,"",new Correction(0,"teh","the",""),0);
            Check(hist.Plan("a",4,"thel",1,15000)!=null&&hist.Plan("a",4,"thel",1,15001)==null,"15-second boundary");
            var conf=new Settings{FilePath=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString(),"test.txt")};
            try{
                conf.Custom.Add(new Rule("thik","thích","Từ điển riêng"));conf.Save();conf.Accents=true;conf.Save();
                var loaded=new Settings{FilePath=conf.FilePath};loaded.Load();
                Check(loaded.Accents&&loaded.Custom.Count==1&&loaded.Custom[0].To=="thích","Preferences and custom dictionary saved");
                loaded.Dark=true;loaded.UseL=false;loaded.Apps.Add("chrome");loaded.Exclude("Mik");
                for(int k=0;k<3;k++)loaded.Observe("viêen","viên",0);
                loaded.Save();var reboot=new Settings{FilePath=loaded.FilePath};reboot.Load();
                Check(reboot.Dark&&!reboot.UseL&&reboot.Apps.Contains("chrome")&&reboot.Stats[0].Ready,"Reload preferences and review queue");
                var copy=new Settings();copy.Add("thik","thương");
                string backup=Path.Combine(Path.GetDirectoryName(loaded.FilePath),"test-backup.tsv");
                loaded.Write(backup,true);copy.Read(backup,true);File.Delete(backup);
                Check(copy.UseL&&!copy.Dark&&copy.Custom[0].To=="thương"&&copy.Stats[0].Ready&&copy.Exceptions.Contains("mik"),"Merge backup, keep settings and custom words");
            }finally{if(File.Exists(conf.FilePath)){File.Delete(conf.FilePath);Directory.Delete(Path.GetDirectoryName(conf.FilePath));}}
            AiTests.Run(Check);
            Console.WriteLine("Fails "+fails);return fails;
        }
        if(args[0]=="target"){
            if(args[1].StartsWith("win")){
                var f=new Win.Form{Text="Kiểm tra Viết Đúng"};
                Win.TextBoxBase t=args[1].StartsWith("winrich")?(Win.TextBoxBase)new Win.RichTextBox():new Win.TextBox{UseSystemPasswordChar=args[1].EndsWith("pass")};
                t.Text="Tôi đnag ";t.Width=260;
                f.Controls.Add(t);f.Shown+=delegate{f.Activate();t.Focus();t.Select(t.TextLength,0);};
                f.FormClosing+=delegate{Console.WriteLine(t.Text);};Win.Application.Run(f);
            }else{
                Window win=new Window{Title="Kiểm tra Viết Đúng",Width=340,Height=130,WindowStartupLocation=WindowStartupLocation.CenterScreen};
                var t=new TextBox{Text="Tôi đnag",AcceptsReturn=true,FontSize=24};
                win.Content=t;win.Loaded+=delegate{win.Activate();t.Focus();t.Select(t.Text.Length,0);};
                win.Closed+=delegate{Console.WriteLine(t.Text);};win.ShowDialog();
            }
            return 0;
        }
        var live=new Live{Rules=e,Active=true,Report=Console.WriteLine};
        var child=Process.Start(new ProcessStartInfo(typeof(Test).Assembly.Location,"target "+args[0]){UseShellExecute=false,RedirectStandardOutput=true,StandardOutputEncoding=System.Text.Encoding.UTF8});
        live.TestOnlyProcess=child.Id;if(!args[0].EndsWith("ai"))live.Start();
        for(int t=0;t<150&&!child.HasExited;t++){
            child.Refresh();
            if(child.MainWindowHandle!=IntPtr.Zero)break;
            Thread.Sleep(100);
        }
        Thread.Sleep(450);child.Refresh();
        try{
            var target=child.MainWindowHandle;
            var box=AutomationElement.FromHandle(target).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
            if(args[0].StartsWith("win")){
                if(box==null)box=AutomationElement.FromHandle(target).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
                var hwnd=new IntPtr(box.Current.NativeWindowHandle);
                if(args[0].EndsWith("labai")){live.ExerciseTestControl(hwnd,Check);return fails;}
                if(args[0].EndsWith("ai")){
                    SetForegroundWindow(target);box.SetFocus();Thread.Sleep(220);
                    live.ExerciseRealField(target,hwnd,Check);
                    return fails;
                }
                int caret;
                string text=Native.Read(hwnd,out caret);
                Console.WriteLine("Native "+box.Current.ClassName+" ["+text+"] caret "+caret);
                if(args[0].EndsWith("pass"))Check(text==null,"No password read");
                else{
                    Check(text=="Tôi đnag ","Read native");
                    if(text!=null){
                        var fix=e.Tail(text);
                        Check(!Native.Replace(hwnd,caret,fix,delegate{return false;}),"Skip on focus change");
                        Check(Native.Replace(hwnd,caret,fix,delegate{return true;}),"Replace in external process");
                        text=Native.Read(hwnd,out caret);Check(text=="Tôi đang ","Native updated ["+text+"]");
                        Check(Native.Replace(hwnd,caret,new Correction(0,fix.To,fix.From,""),delegate{return true;}),"Undo");
                        string baseline=Native.Read(hwnd,out caret);
                        var history=new History();
                        history.Register("external",caret,baseline,fix);
                        Check(Native.Replace(hwnd,caret,fix,delegate{return true;}),"First external correction");
                        Native.Read(hwnd,out caret);
                        Native.Replace(hwnd,caret,new Correction(0,"","khôgn ",""),delegate{return true;});
                        text=Native.Read(hwnd,out caret);var second=e.Tail(text);
                        history.Register("external",caret,text,second);
                        Check(Native.Replace(hwnd,caret,second,delegate{return true;}),"Second external correction");
                        foreach(var wanted in new[]{"Tôi đang khôgn ","Tôi đnag khôgn "}){
                            Native.Read(hwnd,out caret);
                            Native.Replace(hwnd,caret,new Correction(0,"","l",""),delegate{return true;});
                            text=Native.Read(hwnd,out caret);
                            var action=history.Plan("external",caret,text,1,History.Tick());
                            if(action==null)throw new Exception("no action");
                            Check(Native.Replace(hwnd,caret,action.Patch,delegate{return true;}),"Apply L to external text");
                            history.Commit(action);
                            text=Native.Read(hwnd,out caret);
                            Check(text==wanted,"External L result ["+text+"]");
                        }
                        Native.Replace(hwnd,caret,new Correction(0,"khôgn ","",""),delegate{return true;});
                    }
                }
                return fails;
            }
            if(box!=null){box.SetFocus();Console.WriteLine("Own test element active? "+box.Current.HasKeyboardFocus);}
            SetForegroundWindow(target);Thread.Sleep(500);
            Console.WriteLine("Own test element focused now? "+(box!=null&&box.Current.HasKeyboardFocus));
            Console.WriteLine("Target: "+target+" pid "+child.Id+" foreground "+Live.GetForegroundWindow()+" interactive "+Environment.UserInteractive+" session "+child.SessionId);
            if(args[0]=="wpf"||target==IntPtr.Zero||Live.GetForegroundWindow()!=target){
                Console.WriteLine("WPF text provider only, no simulated input.");
                if(box!=null&&!box.Current.IsPassword){
                    var p=(TextPattern)box.GetCurrentPattern(TextPattern.Pattern);
                    string value=Live.Before(p);
                    Check(value=="Tôi đnag","WPF provider ["+value+"]");
                    Check(e.Tail(value+" ").To=="đang ","WPF tail match");
                    return fails;
                }
                return 3;
            }
            var elem=AutomationElement.FocusedElement;
            Console.WriteLine("Focus "+elem.Current.ControlType.ProgrammaticName+" pid "+elem.Current.ProcessId+" pw? "+elem.Current.IsPassword);
            if(!elem.Current.IsPassword)Console.WriteLine("Before "+((ValuePattern)elem.GetCurrentPattern(ValuePattern.Pattern)).Current.Value);
            if(Live.GetForegroundWindow()!=target)return 3;
            keybd_event(32,0,0,UIntPtr.Zero);int error=Marshal.GetLastWin32Error();Thread.Sleep(85);keybd_event(32,0,2,UIntPtr.Zero);
            Console.WriteLine("Windows event status "+error);
            Thread.Sleep(900);
            if(!elem.Current.IsPassword){
                string got=((ValuePattern)elem.GetCurrentPattern(ValuePattern.Pattern)).Current.Value;
                Check(got=="Tôi đang ","live text ["+got+"]");
                live.RequestUndo();Thread.Sleep(650);
            }
        }finally{
            live.Stop=true;child.CloseMainWindow();if(child.WaitForExit(1800)){
                string result=child.StandardOutput.ReadToEnd().TrimEnd('\n','\r');
                Check(result.TrimEnd()=="Tôi đnag","final ["+result+"]");
            }
        }
        return fails;
    }
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll",SetLastError=true)]static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
}
