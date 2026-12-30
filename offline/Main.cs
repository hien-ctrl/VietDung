using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using System.Text.RegularExpressions;

[assembly:AssemblyTitle("Viết Đúng")]
[assembly:AssemblyProduct("Viết Đúng")]
[assembly:AssemblyDescription("Công cụ sửa chính tả tiếng Việt trên Windows")]
[assembly:AssemblyVersion("1.2.0.0")]
namespace VietDung {
class Program {
    [STAThread] static int Main(){
        try{
            bool first;
            using(var mutex=new Mutex(true,@"Local\VietDung_Spelling_01",out first))
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\VietDung_Show_01")){
                if(!first){
                    signal.Set();
                    if((System.Diagnostics.Process.GetProcessesByName("VietDung").Length>0||System.Diagnostics.Process.GetProcessesByName("VietDung-1.1").Length>0||System.Diagnostics.Process.GetProcessesByName("VietDung-AI-2.0").Length>0||System.Diagnostics.Process.GetProcessesByName("VietDung-AI-2.0.1").Length>0)&&!Environment.GetCommandLineArgs().Contains("--tray"))
                        MessageBox.Show("Hãy thoát phiên bản Viết Đúng đang chạy ở khay hệ thống rồi mở lại bản 1.2.","Viết Đúng 1.2");
                    return 0;
                }
                var app=new Application();
                var view=new MainScreen();
                var listener=ThreadPool.RegisterWaitForSingleObject(signal,delegate{view.Dispatch(view.Show);},null,Timeout.Infinite,false);
                var code=app.Run(view.Window);
                listener.Unregister(null);
                return code;
            }
        }catch(Exception ex){
#if PREVIEW
            Console.WriteLine(ex.ToString());
#else
            MessageBox.Show("Không thể mở Viết Đúng.\n"+ex.GetBaseException().Message,"Viết Đúng",MessageBoxButton.OK,MessageBoxImage.Warning);
#endif
            return 1;
        }
    }
}
class MainScreen {
    public Window Window;
    Settings settings=new Settings();
    Live live=new Live();
    TextBox editor;
    CheckBox power;
    Forms.NotifyIcon tray;
    Forms.ToolStripItem toggle;
    IntPtr handle;
    bool mainKey,undoKey;
    int total;
    readonly History history=new History();
    readonly Learner learner=new Learner();
    readonly DispatcherTimer tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
    readonly DispatcherTimer delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
    readonly DispatcherTimer flush=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
    bool dirty,loadingFailed,sample;
    int lastL;
    readonly DispatcherTimer settleWord=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(800)};
    string lastMessage="";
    int notifiedAt;
    void TrackNote(string value){
        lastMessage=value;Label("TrackNote").Text=value;Label("TrackNote").ToolTip=value;
    }
    void AddOccurrence(){
        if(!settings.Learn||loadingFailed){TrackNote("Hãy bật Tự học và kiểm tra quyền lưu hồ sơ.");return;}
        string a=Settings.Clean(Box("Wrong").Text).ToLowerInvariant(),b=Settings.Clean(Box("RightWord").Text).ToLowerInvariant();
        if(!Engine.Valid(a,b)||live.Rules.Excluded(a)||live.Rules.Excluded(b)){
            TrackNote("Nhập hai từ khác nhau, chỉ dùng chữ và dấu cách. Kiểm tra cả mục Ngoại lệ.");return;
        }
        Record(a,b,0);
        Radio("AllStats").IsChecked=true;
        Box("Wrong").Clear();Box("RightWord").Clear();Box("Wrong").Focus();
    }
    void StudyEditor(bool beforeEdit=false){
        if(!settings.Learn||!live.Active||loadingFailed||sample)return;
        int pos=editor.SelectionStart+editor.SelectionLength;
        if(editor.SelectionLength>0&&(!beforeEdit||!Learner.PossibleSelection(editor.SelectedText)))return;
        if(beforeEdit&&editor.SelectionLength==0){
            if(learner.Editing)return;
            int end=pos;
            while(end<editor.Text.Length&&end-pos<32&&char.IsLetter(editor.Text[end]))end++;
            pos=end;
        }
        if(pos<1)return;
        var text=editor.Text.Substring(Math.Max(0,pos-104),Math.Min(pos,104));
        var rule=learner.Sample(live.Rules,"editor",text,pos,History.Tick(),true,beforeEdit);
        if(rule!=null)Record(rule.From,rule.To,0);
    }
    bool trayStart=Environment.GetCommandLineArgs().Skip(1).Contains("--tray");
    const string ExampleText="Tôi đnag suy nghỉ về cách sữa xe. Tôi thích uống sửa tươi.\r\ntoi dang hoc. Teh studnet recieved a mesage.";
    T Get<T>(string name) where T:class{return (T)Window.FindName(name);}
    TextBlock Label(string name){return Get<TextBlock>(name);}
    Button Btn(string name){return Get<Button>(name);}
    TextBox Box(string name){return Get<TextBox>(name);}
    CheckBox Switch(string name){return Get<CheckBox>(name);}
    RadioButton Radio(string name){return Get<RadioButton>(name);}
    static Brush Color(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    static Visibility Visible(bool value){return value?Visibility.Visible:Visibility.Collapsed;}
    public void Dispatch(Action a){if(!Window.Dispatcher.HasShutdownStarted)Window.Dispatcher.BeginInvoke(a);}
    static Stream Resource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
    [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    public MainScreen(){
        using(var s=Resource("view"))Window=(Window)XamlReader.Load(s);
        using(var s=Resource("logo")){
            var source=BitmapFrame.Create(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            Window.Icon=source;
            Get<Image>("Mark").Source=source.Decoder.Frames.OrderByDescending(f=>f.PixelWidth).First();
        }
        power=Switch("Power");editor=Box("Editor");
        editor.IsUndoEnabled=true;
        Window.Height=Math.Max(Window.MinHeight,Math.Min(Window.Height,SystemParameters.WorkArea.Height-10));
        bool loaded=true;
#if !PREVIEW
        try{settings.Load();}catch{loaded=false;}
#endif
        loadingFailed=!loaded;
        foreach(string name in Settings.Fields){
            var attr=typeof(Settings).GetField(name);
            var control=Switch(name);
            control.IsChecked=(bool)attr.GetValue(settings);
            control.Click+=delegate{
                attr.SetValue(settings,control.IsChecked==true);
                if(name=="Dark")Theme();
                if(name=="Learn"){learner.Clear();TrackNote(settings.Learn?"Đã bật tự học. Bạn cũng có thể nhập một cặp từ ở đây.":"Tự học đang tắt.");}
                Apply(true);
                if(name=="Learn")Study();
            };
        }
        Theme();
        try{Switch("Startup").IsChecked=Startup.Exists();}catch{Switch("Startup").IsChecked=false;}
        Switch("Startup").Click+=delegate{
            try{Startup.Change(Switch("Startup").IsChecked==true);}
            catch(Exception err){Switch("Startup").IsChecked=Startup.Exists();Warn("Không đổi được chế độ khởi động. "+err.Message);}
        };
        Apply(false);
        foreach(string tab in new[]{"Home","Learn","Dict","Skip","Prefs"}){
            Radio(tab+"Tab").Checked+=delegate{
                foreach(string item in new[]{"Home","Learn","Dict","Skip","Prefs"})Get<Grid>(item=="Learn"?"Study":item).Visibility=Visible(tab==item);
                if(tab=="Dict")Refresh();
                if(tab=="Learn")Study();
                if(tab=="Skip")ShowExceptions();
                if(tab=="Home")editor.Focus();
            };
        }
        Btn("Review").Click+=delegate{
            Radio("LearnTab").IsChecked=true;
            Radio(settings.Stats.Any(v=>v.Ready)?"Suggestions":"AllStats").IsChecked=true;
        };
        Radio("Suggestions").Checked+=delegate{Study();};
        Radio("AllStats").Checked+=delegate{Study();};
        Get<ListBox>("Stats").AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler(Decide));
        Btn("ClearStats").Click+=delegate{
            if(settings.Stats.Count>0&&MessageBox.Show(Window,"Xóa các cặp đang học và thống kê? Các từ đã ghi nhớ vẫn còn trong từ điển riêng.","Viết Đúng",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes){
                settings.Stats.Clear();learner.Clear();TrackNote("Đã xóa thống kê trên máy.");Study();Apply(true);
            }
        };
        Btn("Backup").Click+=delegate{Transfer(false);};
        Btn("Import").Click+=delegate{Transfer(true);};
        foreach(var id in new[]{"Names","Apps"}){
            BindHint("Input"+id,"Help"+id);
            Btn("Plus"+id).Click+=delegate{ExceptionAdd(id);};
            Box("Input"+id).KeyDown+=delegate(object o,KeyEventArgs a){if(a.Key==Key.Enter){ExceptionAdd(id);a.Handled=true;}};
            Get<ListBox>(id).AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler(ExceptionRemove));
        }
        power.Click+=delegate{SetActive(power.IsChecked==true);};
        Btn("Tray").Click+=delegate{Hide();};
        Btn("Example").Click+=delegate{
            if(editor.Text.Length>0&&!String.IsNullOrWhiteSpace(editor.Text))editor.AppendText("\r\n");
            editor.AppendText(ExampleText);sample=editor.Text==ExampleText;history.Clear();
            editor.CaretIndex=editor.Text.Length;editor.Focus();editor.ScrollToEnd();Note("Nhấn “Sửa cả đoạn” để thử các quy tắc.");
        };
        Btn("Copy").Click+=delegate{
            try{if(editor.Text.Length==0){Note("Chưa có nội dung để sao chép.");return;}Clipboard.SetText(editor.Text);Note("Đã sao chép văn bản.");}
            catch{Note("Bộ nhớ tạm đang bận. Hãy thử lại.");}
        };
        Btn("Revert").Click+=delegate{Revert();};
        Btn("Correct").Click+=delegate{Whole();};
        BindHint("Wrong","WrongHint");BindHint("RightWord","RightHint");
        Btn("AddOccurrence").Click+=delegate{AddOccurrence();};
        Box("Wrong").KeyDown+=delegate(object sender,KeyEventArgs a){if(a.Key==Key.Enter){Box("RightWord").Focus();a.Handled=true;}};
        Box("RightWord").KeyDown+=delegate(object sender,KeyEventArgs a){if(a.Key==Key.Enter){AddOccurrence();a.Handled=true;}};
        live.LearningState=delegate(string status){Dispatch(delegate{
            if(settings.Learn&&unchecked((uint)(History.Tick()-notifiedAt))>10000)TrackNote(status);
        });};
        editor.PreviewKeyDown+=delegate(object sender,KeyEventArgs a){
            if(a.Key==Key.Back||a.Key==Key.Delete||editor.SelectionLength>0)StudyEditor(true);
            else if(a.Key==Key.Enter||a.Key==Key.Tab)StudyEditor();
        };
        editor.PreviewTextInput+=delegate{if(editor.SelectionLength>0)StudyEditor(true);};
        settleWord.Tick+=delegate{settleWord.Stop();if(editor.IsKeyboardFocusWithin)StudyEditor();};
        editor.TextChanged+=delegate{
            settleWord.Stop();if(live.Active&&settings.Learn&&editor.IsKeyboardFocusWithin)settleWord.Start();
            Label("Placeholder").Visibility=Visible(editor.Text.Length==0);
            sample=false;
            delay.Stop();
            Note(editor.Text.Length==0?"Nhập văn bản hoặc chọn “Thử câu mẫu”.":"Nhấn Space để tự sửa hoặc chọn “Sửa cả đoạn”.");
        };
        editor.PreviewKeyUp+=delegate(object sender,KeyEventArgs a){
            if(Keyboard.Modifiers!=ModifierKeys.None)return;
            if(a.Key==Key.Space&&live.Active)AtCaret();
            if(a.Key==Key.L&&settings.UseL&&history.Count(History.Tick())>0&&editor.SelectionLength==0){
                lastL=History.Tick();delay.Stop();delay.Start();
            }
        };
        editor.LostKeyboardFocus+=delegate{delay.Stop();settleWord.Stop();if(learner.Editing)StudyEditor();};
        delay.Tick+=delegate{
            delay.Stop();
            if(!live.Active||!settings.UseL||editor.SelectionLength>0||!editor.IsKeyboardFocusWithin)return;
            int n=History.Letters(editor.Text.Substring(0,editor.CaretIndex),true);
            if(n>0)Revert(n);
        };
        tick.Tick+=delegate{Clock();};tick.Start();
        flush.Tick+=delegate{flush.Stop();Persist();};
        live.Observe=delegate(string a,string b,int kind){Dispatch(delegate{Record(a,b,kind);});};
        BindHint("Source","PH1");BindHint("Dest","PH2");BindHint("Search","PH3");
        Box("Search").TextChanged+=delegate{Refresh();};
        Btn("Add").Click+=delegate{Add();};
        Box("Source").KeyDown+=delegate(object sender,KeyEventArgs a){if(a.Key==Key.Return)Box("Dest").Focus();};
        Box("Dest").KeyDown+=delegate(object sender,KeyEventArgs a){if(a.Key==Key.Return)Add();};
        Radio("Own").Checked+=delegate{Refresh();};
        Radio("All").Checked+=delegate{Refresh();};
        Get<ListBox>("Entries").AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler(Remove));
        live.Changed=delegate{Dispatch(delegate{total++;Counts();});};
        if(!loaded)Note("Không đọc được tùy chọn. Đang dùng cài đặt mặc định.");
        Window.ContentRendered+=delegate{
#if PREVIEW
            Dispatch(Preview);
#else
            if(trayStart){trayStart=false;Window.Hide();}else editor.Focus();
#endif
        };
#if PREVIEW
        live.TestOnlyProcess=System.Diagnostics.Process.GetCurrentProcess().Id;
#endif
        Window.SourceInitialized+=delegate{Ready();};
        Window.Closed+=delegate{
            live.Active=false;live.Stop=true;settleWord.Stop();tick.Stop();delay.Stop();flush.Stop();if(dirty)Persist();
            if(mainKey)UnregisterHotKey(handle,1);
            if(undoKey)UnregisterHotKey(handle,2);
            if(tray!=null){tray.Visible=false;tray.Dispose();}
        };
        SetActive(true);
    }
    void BindHint(string input,string hint){
        Box(input).TextChanged+=delegate{Label(hint).Visibility=Visible(Box(input).Text.Length==0);};
    }
    void Note(string message){Label("EditorMessage").Text=message;Label("EditorMessage").ToolTip=message;}
    void Warn(string message){MessageBox.Show(Window,message,"Viết Đúng 1.2",MessageBoxButton.OK,MessageBoxImage.Information);}
    void Counts(){
        Label("Counts").Text=live.Rules.Count.ToString("N0",new System.Globalization.CultureInfo("vi-VN"))+" quy tắc đang dùng   ·   Đã sửa "+total+" lỗi trong phiên";
        int ready=settings.Stats.Count(v=>v.Ready);
        Label("LearnCount").Text=!settings.Learn?"Tự học đang tắt":ready>0?ready+" đề xuất chờ duyệt":"Tự học đang bật";
        Radio("LearnTab").Content="Tự học"+(ready>0?" ("+ready+")":"");
        Btn("Review").Content=ready>0?"Duyệt đề xuất  →":"Xem từ thường sai  →";
    }
    void Clock(){
        int now=delay.IsEnabled?lastL:History.Tick();
        learner.Expire(now);
        int n=history.Count(now),left=history.Left(now);
        Btn("Revert").IsEnabled=n>0;
        if(!Window.IsActive&&live.Pending>0){n=live.Pending;left=live.Remaining;}
        Label("Timer").Text=!settings.UseL?"Đã tắt phím L. Bạn có thể bật lại trong Cài đặt.":n>0?
            "Có thể hoàn tác "+n+" lần. Lần mới nhất còn "+left+" giây.":"Trong 15 giây, nhấn riêng phím L để lùi một lần sửa. Nhấn tiếp để lùi thêm.";
    }
    void Persist(){
        if(loadingFailed)return;
        try{settings.Save();dirty=false;}
        catch{Label("Counts").Text="Không lưu được tùy chọn trên máy";dirty=true;}
    }
    void Apply(bool save){
        live.Rules=new Engine(settings);live.Word=settings.Word;live.Browser=settings.Browser;live.Others=settings.Others;
        live.Chat=settings.Chat;live.UseL=settings.UseL;Counts();Clock();
        if(save)Persist();
        Status();
    }
    void Theme(){
        Window.Resources["clrF4F6F6"]=Color(settings.Dark?"#10191D":"#F4F6F6");
        Window.Resources["clr172E30"]=Color(settings.Dark?"#E6F2F2":"#172E30");
        Window.Resources["clr183537"]=Color(settings.Dark?"#ECF6F6":"#183537");
        Window.Resources["clr586F73"]=Color(settings.Dark?"#A9C1C5":"#586F73");
        Window.Resources["clrFBFCFC"]=Color(settings.Dark?"#142329":"#FBFCFC");
        Window.Resources["clrDFE7E6"]=Color(settings.Dark?"#2C434B":"#DFE7E6");
        Window.Resources["clrEDF4F3"]=Color(settings.Dark?"#274047":"#EDF4F3");
        Window.Resources["clr275455"]=Color(settings.Dark?"#BDECE1":"#275455");
        Window.Resources["clrD9E4E1"]=Color(settings.Dark?"#30494F":"#D9E4E1");
        Window.Resources["clr087966"]=Color(settings.Dark?"#6AE1BC":"#087966");
        Window.Resources["clr5B7073"]=Color(settings.Dark?"#BDD1D5":"#5B7073");
        Window.Resources["clrF2F6F5"]=Color(settings.Dark?"#24393C":"#F2F6F5");
        Window.Resources["clrE1F5ED"]=Color(settings.Dark?"#254D46":"#E1F5ED");
        Window.Resources["clr006957"]=Color(settings.Dark?"#7AECC8":"#006957");
        Window.Resources["clrCFDDDB"]=Color(settings.Dark?"#40575D":"#CFDDDB");
        Window.Resources["clr0B7666"]=Color(settings.Dark?"#82EAC8":"#0B7666");
        Window.Resources["clrF5F7F7"]=Color(settings.Dark?"#254044":"#F5F7F7");
        Window.Resources["clrDCE4E3"]=Color(settings.Dark?"#476365":"#DCE4E3");
        Window.Resources["clrE7ECEB"]=Color(settings.Dark?"#31464C":"#E7ECEB");
        Window.Resources["clrE1E8E6"]=Color(settings.Dark?"#243A40":"#E1E8E6");
        Window.Resources["clr103F39"]=Color(settings.Dark?"#DBFFF4":"#103F39");
        Window.Resources["clr75898B"]=Color(settings.Dark?"#97B2B9":"#75898B");
        Window.Resources["clr0C7966"]=Color(settings.Dark?"#67DFC3":"#0C7966");
        Window.Resources["clr51857A"]=Color(settings.Dark?"#82CABA":"#51857A");
        Window.Resources["clr066955"]=Color(settings.Dark?"#7AECC8":"#066955");
        Window.Resources["clrA23C36"]=Color(settings.Dark?"#FF998F":"#A23C36");
        Window.Resources["clrFFF1F0"]=Color(settings.Dark?"#563630":"#FFF1F0");
        Window.Resources["clr5A7475"]=Color(settings.Dark?"#AAC4CA":"#5A7475");
        Window.Resources["clrWhite"]=Color(settings.Dark?"#19292F":"White");
    }
    void SetActive(bool value){
        live.Active=value;power.IsChecked=value;
        if(!value){settleWord.Stop();learner.Clear();}
        Get<Border>("Banner").Background=Color(value?"#0B5048":"#41575F");
        Get<System.Windows.Shapes.Ellipse>("Dot").Fill=Color(value?"#9FF5BA":"#FFE6A6");
        Label("StateText").Text=value?"Đang bật":"Tạm dừng";
        Status();
        if(toggle!=null)toggle.Text=value?"Tạm dừng tự sửa":"Bật tự sửa";
        if(tray!=null)tray.Text=value?"Viết Đúng • Đang bật":"Viết Đúng • Tạm dừng";
    }
    void Status(){
        Label("Detail").Text=!live.Active?"Tự sửa đã dừng. Bạn vẫn có thể dùng nút Sửa cả đoạn.":
            !(settings.Word||settings.Browser||settings.Chat||settings.Others)?"Chỉ sửa trong ô gõ thử. Mở Cài đặt để chọn ứng dụng khác.":
            "Nhấn Space sau mỗi từ để sửa lỗi trong các ô nhập được hỗ trợ.";
    }
    void Ready(){
        handle=new WindowInteropHelper(Window).Handle;
        HwndSource.FromHwnd(handle).AddHook(Hook);
        mainKey=RegisterHotKey(handle,1,0x4003,0x77);
#if PREVIEW
        if(!mainKey)Console.WriteLine("Hotkey1 Win32 "+Marshal.GetLastWin32Error());
#endif
        undoKey=RegisterHotKey(handle,2,0x4003,0x5A);
#if PREVIEW
        if(!undoKey)Console.WriteLine("Hotkey2 Win32 "+Marshal.GetLastWin32Error());
#endif
        Label("Hotkeys").Text="Ctrl + Alt + F8 để bật hoặc tạm dừng"+(mainKey?".":" trong app.")+" Ctrl + Alt + Z để hoàn tác"+(undoKey?".":" trong app.");
        Window.PreviewKeyDown+=delegate(object sender,KeyEventArgs a){
            if(a.IsRepeat||Keyboard.Modifiers!=(ModifierKeys.Control|ModifierKeys.Alt))return;
            var key=a.Key==Key.System?a.SystemKey:a.Key;
            if(!mainKey&&key==Key.F8){SetActive(!live.Active);a.Handled=true;}
            if(!undoKey&&key==Key.Z&&editor.IsKeyboardFocusWithin){Revert();a.Handled=true;}
        };
        tray=new Forms.NotifyIcon();
        using(var s=Resource("logo"))tray.Icon=new System.Drawing.Icon(s,32,32);
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("Mở Viết Đúng",null,delegate{Show();});
        toggle=menu.Items.Add("Tạm dừng tự sửa",null,delegate{SetActive(!live.Active);});
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Thoát",null,delegate{Window.Close();});
        tray.ContextMenuStrip=menu;
        tray.DoubleClick+=delegate{Show();};
        tray.Visible=true;
        SetActive(true);live.Start();
    }
    public void Show(){Window.Show();Window.WindowState=WindowState.Normal;Window.Activate();}
    void Hide(){Window.Hide();tray.ShowBalloonTip(2200,"Viết Đúng","Nhấp đúp vào biểu tượng để mở lại. Nhấp phải để tạm dừng hoặc thoát.",Forms.ToolTipIcon.Info);}
    IntPtr Hook(IntPtr h,int msg,IntPtr code,IntPtr info,ref bool handled){
        if(msg==0x0312){
            if(code.ToInt32()==1)SetActive(!live.Active);
            if(code.ToInt32()==2){
                if(Window.IsActive){if(editor.IsKeyboardFocusWithin)Revert();}
                else live.RequestUndo();
            }
            handled=true;
        }
        return IntPtr.Zero;
    }
    void AtCaret(){
        int pos=editor.CaretIndex;
        if(pos==0||editor.SelectionLength!=0)return;
        string preceding=editor.Text.Substring(Math.Max(0,pos-220),Math.Min(pos,220));
        var pair=learner.See(live.Rules,"editor",preceding,pos,History.Tick());
        if(pair!=null)Record(pair.From,pair.To,0);
        var c=live.Rules.Tail(preceding);if(c==null)return;
        history.Register("editor",pos,preceding,c);
        editor.Select(pos-c.From.Length,c.From.Length);editor.SelectedText=c.To;
        editor.Select(pos-c.From.Length+c.To.Length,0);
        total++;learner.AfterAutomaticEdit(pos,c);var simple=c.Plain();
        Record(simple.From,simple.To,1);Counts();Clock();Note(simple.From+"   →   "+simple.To+"   ·   "+c.Group);
    }
    void Whole(){
        string text=editor.Text;
        if(text.Length==0){Note("Hãy nhập văn bản hoặc chèn câu mẫu.");editor.Focus();return;}
        int count;var changes=new List<Correction>();var prefixes=new List<string>();
        var result=live.Rules.Rewrite(text,out count,delegate(Correction c,string end){
            changes.Add(c);prefixes.Add(end.Substring(0,end.Length-c.To.Length));
        });
        if(result==text){Note("Không tìm thấy lỗi theo các quy tắc đang bật.");return;}
        int now=History.Tick();history.Clear();
        for(int i=Math.Max(changes.Count-32,0);i<changes.Count;i++){
            var c=changes[i];history.Push("editor",c.Index,prefixes[i],c,now);
        }
        if(!sample&&settings.Learn){
            foreach(var c in changes.Take(500))settings.Observe(c.From,c.To,1);
            dirty=true;flush.Start();
        }
        editor.SelectAll();editor.SelectedText=result;editor.Select(editor.Text.Length,0);
        total+=count;Counts();Clock();Note("Đã sửa "+count+" lỗi. Nhấn Hoàn tác để lùi từng lần.");
        editor.Focus();learner.Clear();
    }
    void Revert(int letters=0){
        int now=letters==0?History.Tick():lastL;
        if(editor.SelectionLength!=0||history.Count(now)==0)return;
        int pos=editor.CaretIndex;
        var plan=history.Plan("editor",pos,editor.Text.Substring(0,pos),letters,now);
        if(plan==null){if(letters==0)Note("Hãy đặt con trỏ sau từ vừa sửa, trong cùng đoạn văn.");return;}
        var patch=plan.Patch;
        editor.Select(patch.Index,patch.From.Length);editor.SelectedText=patch.To;
        editor.Select(patch.Index+patch.To.Length,0);
        history.Commit(plan);learner.Clear();
        foreach(var c in plan.Changes)Record(c.From,c.To,2);
        Note("Đã khôi phục “"+plan.Changes.Last().From+"”.");Clock();editor.Focus();
    }
    void Record(string a,string b,int kind){
        if(!settings.Learn||loadingFailed)return;
        var entry=settings.Observe(a,b,kind);if(entry==null)return;
        dirty=true;flush.Start();
        if(kind==0||kind==2){
            notifiedAt=History.Tick();
            TrackNote(entry.From+"  →  "+entry.To+"   ·   "+entry.Summary+(entry.Ready?"   ·   Đã chuyển vào Chờ duyệt":""));
            if(kind==0&&Window.IsActive&&editor.IsKeyboardFocusWithin)Note(lastMessage);
        }
        if(entry.Ready&&((kind==0&&entry.Manual==2)||(kind==2&&entry.Reverted==2))){
            if(tray!=null&&!Window.IsVisible)tray.ShowBalloonTip(2500,"Viết Đúng","Bạn có đề xuất mới. Vào Tự học để duyệt.",Forms.ToolTipIcon.Info);
            if(Window.IsVisible)Note("Có đề xuất mới. Mở Tự học để duyệt.");
        }
        Counts();if(Radio("LearnTab").IsChecked==true)Study();
    }
    void Study(){
        int ready=settings.Stats.Count(v=>v.Ready);
        Radio("Suggestions").Content="Chờ duyệt ("+ready+")";
        bool pending=Radio("Suggestions").IsChecked==true;
        var list=settings.Stats.Where(v=>!pending||v.Ready).ToList();
        Btn("AddOccurrence").IsEnabled=settings.Learn&&!loadingFailed;
        Radio("AllStats").Content="Từ thường sai ("+settings.Stats.Count+")";
        Get<ListBox>("Stats").ItemsSource=list;
        Get<StackPanel>("Blank").Visibility=Visible(list.Count==0);
        Label("BlankLabel").Text=!settings.Learn?"Tự học đang tắt":pending?"Chưa có từ cần duyệt":"Chưa có dữ liệu";
        Label("BlankNote").Text=!settings.Learn?"Bật công tắc phía trên để học từ các lần sửa tiếp theo.":pending?"Bạn quyết định từ nào sẽ được ghi nhớ.":"Hãy thử sửa một từ trong ô soạn thảo.";
        Label("StudyNote").Text=pending?"Hoàn tác cùng một cặp 2 lần để đề xuất ngoại lệ.":"Mới nhất ở trên  ·  App tự sửa không tính vào 2 lần.";
    }
    void Decide(object sender,RoutedEventArgs args){
        var b=args.OriginalSource as Button;if(b==null)return;
        var item=b.DataContext as Entry;if(item==null||!item.Ready)return;
        if((string)b.Tag=="Accept"){
            if(item.Refusal)settings.Exclude(item.From);
            else{
                var old=settings.Custom.FirstOrDefault(r=>r.From.Equals(item.From,StringComparison.OrdinalIgnoreCase));
                if(old!=null&&old.To!=item.To&&MessageBox.Show(Window,"Thay quy tắc cho “"+item.From+"”?","Viết Đúng",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                settings.Add(item.From,item.To);
            }
        }
        item.Dismissed=true;Apply(true);Study();
        Label("StudyNote").Text=(string)b.Tag=="Ignore"?"Đã bỏ qua đề xuất.":item.Refusal?"Đã thêm vào ngoại lệ.":"Đã lưu trong từ điển riêng.";
    }
    void Transfer(bool import){
        try{
            if(import){
                var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Viết Đúng (*.tsv)|*.tsv",Title="Nhập bản sao từ điển và thống kê"};
                if(dialog.ShowDialog(Window)!=true)return;
                settings.Read(dialog.FileName,true);Apply(true);Study();Label("StudyNote").Text="Đã nhập bản sao và giữ nguyên các từ trùng.";
            }else{
                var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Viết Đúng (*.tsv)|*.tsv",FileName="VietDung-1.2-SaoLuu.tsv",Title="Sao lưu từ điển, ngoại lệ và thống kê"};
                if(dialog.ShowDialog(Window)!=true)return;
                settings.Write(dialog.FileName,true);Label("StudyNote").Text="Đã lưu bản sao.";
            }
        }catch(Exception ex){Warn("Không xử lý được bản sao. "+ex.Message);}
    }
    void ShowExceptions(){
        foreach(var key in new[]{"Names","Apps"}){
            var values=key=="Names"?settings.Exceptions:settings.Apps;
            Get<ListBox>(key).ItemsSource=values.OrderBy(v=>v).ToList();
            Label("Empty"+key).Visibility=Visible(values.Count==0);
        }
    }
    void ExceptionAdd(string name){
        string input=Settings.Clean(Box("Input"+name).Text);
        if(name=="Names"){
            if(!Settings.GoodName(input)){Warn("Nhập một từ hoặc một tên riêng có tối đa bốn tiếng.");return;}
            settings.Exclude(input);
        }else{
            string app=Settings.App(input);if(app==""){Warn("Nhập tên ứng dụng, ví dụ chrome.exe.");return;}
            settings.Apps.Add(app);
        }
        Box("Input"+name).Clear();Apply(true);ShowExceptions();
    }
    void ExceptionRemove(object sender,RoutedEventArgs args){
        var b=args.OriginalSource as Button;if(b==null)return;
        ((string)b.Tag=="Names"?settings.Exceptions:settings.Apps).Remove(b.DataContext as string);
        Apply(true);ShowExceptions();
    }
    void Add(){
        string a=Regex.Replace(Box("Source").Text.Trim(),@"\s+"," ").Normalize();
        string b=Regex.Replace(Box("Dest").Text.Trim(),@"\s+"," ").Normalize();
        if(!Engine.Valid(a,b)){Label("Hint").Text="Nhập hai cụm từ khác nhau. Cụm bên trái cần ít nhất 2 chữ cái.";return;}
        var old=settings.Custom.FirstOrDefault(r=>string.Equals(r.From,a,StringComparison.OrdinalIgnoreCase));
        if(old!=null&&old.To!=b&&MessageBox.Show(Window,"Thay “"+old.To+"” bằng “"+b+"” cho từ “"+a+"”?","Cập nhật từ",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        if(old!=null)settings.Custom.Remove(old);
        settings.Add(a,b);
        Apply(true);Box("Source").Clear();Box("Dest").Clear();Box("Search").Clear();
        Radio("Own").IsChecked=true;Label("Hint").Text="Đã thêm quy tắc. Bạn có thể thử ngay ở Tổng quan.";
        Refresh();Box("Source").Focus();
    }
    void Remove(object sender,RoutedEventArgs args){
        var b=args.OriginalSource as Button;
        if(b==null||(string)b.Tag!="Remove")return;
        var r=b.DataContext as Rule;
        if(r!=null&&settings.Custom.Remove(r)){Apply(true);Refresh();Label("Hint").Text="Đã xóa. Nhấn Thêm từ để tạo lại.";Box("Source").Text=r.From;Box("Dest").Text=r.To;}
    }
    void Refresh(){
        bool own=Radio("Own").IsChecked==true;
        var search=Box("Search").Text.Trim().Normalize();
        IEnumerable<Rule> entries=own?settings.Custom:Engine.Builtins;
        var list=entries.Where(r=>r.From.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||r.To.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).ToList();
        Get<ListBox>("Entries").ItemsSource=list;
        Label("Empty").Visibility=Visible(list.Count==0);
        Label("Empty").Text=search.Length>0?"Không tìm thấy từ phù hợp.":"Các từ bạn thêm sẽ hiện ở đây.";
        Radio("Own").Content="Từ của tôi ("+settings.Custom.Count+")";
        Radio("All").Content="Từ có sẵn ("+Engine.Total+")";
    }
#if PREVIEW
    static IEnumerable<Button> Buttons(DependencyObject root){
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var current=VisualTreeHelper.GetChild(root,i);
            if(current is Button)yield return (Button)current;
            foreach(var child in Buttons(current))yield return child;
        }
    }
    void Shot(string file){
        Window.UpdateLayout();
        var v=(FrameworkElement)Window.Content;
        var bmp=new RenderTargetBitmap((int)v.ActualWidth,(int)v.ActualHeight,96,96,PixelFormats.Pbgra32);
        bmp.Render(v);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var fs=File.Create(file+".png"))png.Save(fs);
    }
    void Preview(){
        try{
            settings.FilePath=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString(),"preview.tsv");
            Shot("home");
            Btn("Example").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Whole();
            Console.WriteLine("Whole "+editor.Text);Shot("result");Revert();
            Console.WriteLine("Undo "+editor.Text);
            editor.Text="đnag ";editor.CaretIndex=editor.Text.Length;AtCaret();
            editor.AppendText("khôgn ");editor.CaretIndex=editor.Text.Length;AtCaret();
            Console.WriteLine("Both: "+editor.Text);
            editor.AppendText("l");editor.CaretIndex=editor.Text.Length;lastL=History.Tick();Revert(1);Console.WriteLine("L: "+editor.Text);
            editor.AppendText("l");editor.CaretIndex=editor.Text.Length;lastL=History.Tick();Revert(1);Console.WriteLine("L again: "+editor.Text);
            if(editor.Text!="đnag khôgn ")throw new Exception("Undo failed");
            for(int i=0;i<2;i++){
                string prefix=i==0?"sinh ":"em ";
                editor.Text=prefix+"viêen";editor.Select(prefix.Length,5);
                StudyEditor(true);editor.SelectedText="viên";editor.Select(editor.Text.Length,0);
                StudyEditor();editor.AppendText(" ");editor.CaretIndex=editor.Text.Length;AtCaret();
                var measured=settings.Stats.Single(q=>q.From=="viêen"&&q.To=="viên");
                if(measured.Manual!=i+1||measured.Ready!=(i==1))throw new Exception("Editor counter mismatch");
                Console.WriteLine("WPF selection replacement "+measured.Summary);
                Record("mik","mình",2);
            }
            Radio("LearnTab").IsChecked=true;
            Box("Wrong").Text="nhậpp";Box("RightWord").Text="nhập";Btn("AddOccurrence").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(!settings.Stats.Any(t=>t.From=="nhậpp"&&t.Manual==1&&!t.Ready))throw new Exception("Manual report");
            Shot("study");Radio("Suggestions").IsChecked=true;Shot("pending");
            settings.Dark=true;Switch("Dark").IsChecked=true;Theme();
            Radio("PrefsTab").IsChecked=true;Shot("settings");
            Radio("DictTab").IsChecked=true;Radio("All").IsChecked=true;Shot("dictionary");
            Radio("SkipTab").IsChecked=true;Box("InputApps").Text="example.exe";ExceptionAdd("Apps");Shot("except");
            Radio("LearnTab").IsChecked=true;Shot("darkstudy");
            for(int k=0;k<2;k++){
                Window.UpdateLayout();
                var button=Buttons(Get<ListBox>("Stats")).First(b=>(string)b.Tag=="Accept"&&b.IsVisible);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            if(live.Rules.Tail("viêen ").To!="viên "||live.Rules.Tail("mik ")!=null)throw new Exception("Approval action failed");
            Console.WriteLine("UI approve, protect and apply passed");
            var reopen=new Settings{FilePath=settings.FilePath};reopen.Load();
            if(!reopen.Dark||!reopen.Exceptions.Contains("mik")||reopen.Custom.Count!=1)throw new Exception("profile re-open");
            Console.WriteLine("UI profile re-open passed");
            Radio("HomeTab").IsChecked=true;
            editor.Text="";Btn("Example").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Whole();
            Shot("night");Window.Width=860;Window.Height=595;
            Window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{Shot("small");Window.Close();}));
        }catch(Exception ex){Console.WriteLine(ex);Application.Current.Shutdown(2);}
    }
#endif
}
}
