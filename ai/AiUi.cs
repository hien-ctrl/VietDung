using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using System.Text.RegularExpressions;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using Forms=System.Windows.Forms;

namespace VietDung {
partial class MainScreen {
#if PREVIEW
    readonly AiTests.Mock fakeService=new AiTests.Mock();
    AiClient ai;
    async Task ExerciseEditor(){
        Radio("AiTab").IsChecked=true;
        Radio("Speed3").IsChecked=true;
        if(Switch("Outside").IsChecked==true||Switch("AutoAi").IsEnabled)throw new Exception("Manual mode");
        Password.Password="preview-fake-key";
        Radio("Provider2").IsChecked=true;
        if(Password.Password.Length!=0)throw new Exception("Key reuse across providers");
        Password.Password="preview-fake-key";
        fakeService.Delay=60;fakeService.Answer="Tôi đang học tiếng Việt.";
        Ping();
        for(int k=0;k<80&&pinging!=null;k++)await Task.Delay(25);
        if(!Label("Feedback").Text.Contains("Đã kết nối Groq"))throw new Exception("Sample connection "+Label("Feedback").Text);
        fakeService.Answer="Tôi đang học.";
        Btn("Enable").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(live.AI==null||live.AI.Wait!=0)throw new Exception("Session save");
        Radio("HomeTab").IsChecked=true;
        editor.Text="Đầu. Tôi đnag học. Cuối.";editor.Select(5,13);
        AskEditor(true);
        for(int k=0;k<80&&writing!=null;k++)await Task.Delay(25);
        if(after==null)throw new Exception("Selection check "+Label("EditorMessage").Text);
        ApplyProposal();
        if(editor.Text!="Đầu. Tôi đang học. Cuối.")throw new Exception("Selection changed neighbor "+editor.Text);
        Revert();
        if(editor.Text!="Đầu. Tôi đnag học. Cuối.")throw new Exception("Selection undo");
        editor.Text="Tôi đnag học ở đây.";editor.Select(0,0);
        AskEditor(true);
        editor.AppendText(" Tôi gõ tiếp.");
        await Task.Delay(150);
        if(before!=null||!editor.Text.EndsWith("Tôi gõ tiếp."))throw new Exception("Stale editor response");
        Radio("AiTab").IsChecked=true;Radio("Speed1").IsChecked=true;
        Switch("OnlyAi").IsChecked=true;Switch("AutoAi").IsChecked=true;
        Btn("Enable").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!OnlyMode||!enabled.Auto)throw new Exception("AI only not enabled");
        Radio("HomeTab").IsChecked=true;
        editor.Text="vườn hồng đpẹ trong ảnh này";editor.CaretIndex=editor.Text.Length;
        fakeService.Answer="Vườn Hồng đẹp trong ảnh này.";
        AskEditor(true);
        for(int k=0;k<200&&writing!=null;k++)await Task.Delay(25);
        if(after!=fakeService.Answer)throw new Exception("AI-only manual preview");
        ApplyProposal();Revert();
        if(editor.Text!="vườn hồng đpẹ trong ảnh này")throw new Exception("AI-only undo");
        Console.WriteLine("AI-only UI and regression case passed");
        Btn("Forget").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(live.AI!=null||Password.Password.Length!=0)throw new Exception("Forget");
        Console.WriteLine("UI sample request, session, provider change, selection, stale result and key deletion passed");
    }
#else
    readonly AiClient ai=new AiClient();
#endif
    readonly DispatcherTimer idle=new DispatcherTimer();
    AiOptions enabled;
    Forms.ToolStripItem aiToggle;
    bool aiPaused,closed,programmatic,initializing=true;
    int provider,version,configVersion;
    CancellationTokenSource writing,pinging;
    int start;
    string before,after;
    string aiPath{get{return Path.Combine(Path.GetDirectoryName(settings.FilePath),"ket-noi-2.0.bin");}}
    PasswordBox Password{get{return Get<PasswordBox>("ApiKey");}}
    void Feedback(string s){
        Label("Feedback").Text=s;
        Label("Feedback").ToolTip=s;
    }
    void InitAi(){
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
#if PREVIEW
        ai=new AiClient(fakeService);
#endif
        live.Client=ai;
        live.AiStatus=delegate(string text){Dispatch(delegate{if(!closed&&live.AI!=null)AiState(text);});};
        bool failed=false;
#if !PREVIEW
        try{enabled=AiOptions.Load(aiPath);}catch{failed=true;}
#endif
        var o=enabled??new AiOptions();
        provider=o.Provider;
        Radio("Provider"+provider).IsChecked=true;
        Radio("Speed"+(o.Wait==0?3:o.Wait==500?0:o.Wait==850?1:2)).IsChecked=true;
        Password.Password=o.Key;
        Box("Model").Text=o.Model;
        Switch("Outside").IsChecked=o.Outside;
        Box("Allowed").Text=o.Apps;
        Box("Allowed").IsEnabled=o.Outside;
        Switch("AutoAi").IsChecked=o.Auto;
        Switch("OnlyAi").IsChecked=o.OnlyAi;
        Switch("Remember").IsChecked=o.Remember;
        for(int i=0;i<3;i++){
            int n=i;
            Radio("Provider"+n).Checked+=delegate{
                if(n==provider)return;
                provider=n;
                Password.Clear();Box("Model").Text=AiOptions.Models[n];
                ChangedDraft();Password.Focus();
            };
            Radio("Speed"+n).Checked+=delegate{SpeedMode();ChangedDraft();};
        }
        SpeedMode();
        Radio("Speed3").Checked+=delegate{SpeedMode();ChangedDraft();};
        Box("Model").TextChanged+=delegate{ChangedDraft();};
        Box("Allowed").TextChanged+=delegate{ChangedDraft();};
        Password.PasswordChanged+=delegate{ChangedDraft();};
        foreach(string k in new[]{"Outside","AutoAi","Remember","OnlyAi"})Switch(k).Click+=delegate{
            if(k=="OnlyAi"&&Switch("OnlyAi").IsChecked==true)Switch("AutoAi").IsChecked=true;
            Box("Allowed").IsEnabled=Switch("Outside").IsChecked==true;
            ChangedDraft();
        };
        Btn("GetKey").Click+=delegate{
            string[] urls={"https://aistudio.google.com/apikey","https://platform.openai.com/api-keys","https://console.groq.com/keys"};
            try{Process.Start(new ProcessStartInfo(urls[provider]){UseShellExecute=true});}
            catch{Feedback("Mở "+urls[provider]+" trong trình duyệt.");}
        };
        Btn("ModelReset").Click+=delegate{Box("Model").Text=AiOptions.Models[provider];};
        Btn("GoAi").Click+=delegate{Radio("AiTab").IsChecked=true;};
        Btn("Ping").Click+=delegate{Ping();};
        Btn("Enable").Click+=delegate{
            AiOptions options=Draft();if(options==null)return;
            try{options.Save(aiPath);}
            catch{Feedback("Không lưu được cấu hình. Kiểm tra quyền thư mục hoặc tắt Lưu khóa.");return;}
            CancelTest();enabled=options;
            SetAiPaused(false);
            Feedback("Đã bật "+options.Name+(options.Remember?" và mã hóa khóa.":" cho phiên này.")+(options.Outside?" Đã cho phép ứng dụng trong danh sách.":" Chỉ trong Viết Đúng."));
            if(!live.Active)Feedback("Đã lưu. Hãy bật lại Tự sửa khi gõ ở Tổng quan.");
        };
        Btn("Forget").Click+=delegate{
            CancelTest();enabled=null;Password.Clear();
            Switch("Remember").IsChecked=false;Switch("Outside").IsChecked=false;Switch("OnlyAi").IsChecked=false;
            Box("Allowed").IsEnabled=false;
            SetAiPaused(false);
            try{if(Directory.Exists(Path.GetDirectoryName(aiPath)))File.Delete(aiPath);Feedback("Đã tắt AI và xóa khóa khỏi ứng dụng.");}
            catch{Feedback("Đã tắt AI nhưng chưa xóa được tệp ket-noi-2.0.bin trên máy.");}
        };
        Btn("Ask").Click+=delegate{AskEditor(true);};
        Btn("IgnoreAi").Click+=delegate{CancelEditor();Note("Đã giữ nguyên văn bản.");editor.Focus();};
        Btn("AcceptAi").Click+=delegate{ApplyProposal();};
        editor.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;if(!e.IsRepeat)AskEditor(true);}
            if(e.Key==Key.Escape&&(before!=null||writing!=null)){CancelEditor();Note("Đã hủy gợi ý.");e.Handled=true;}
        };
        editor.TextChanged+=delegate(object sender,TextChangedEventArgs e){
            CancelEditor();
            if(programmatic||live.AI==null||enabled.Wait==0||!live.Active||!editor.IsKeyboardFocusWithin||!Window.IsActive||editor.Text.Length==0||
               e.Changes.Any(change=>change.AddedLength>48))return;
            idle.Interval=TimeSpan.FromMilliseconds(enabled.Wait);idle.Start();
        };
        editor.SelectionChanged+=delegate{
            if(writing!=null&&(editor.SelectionStart!=requestPos||editor.SelectionLength!=requestSelection))CancelEditor();
        };
        editor.PreviewMouseDown+=delegate{idle.Stop();};
        Window.Deactivated+=delegate{idle.Stop();if(writing!=null)CancelEditor();};
        idle.Tick+=delegate{idle.Stop();AskEditor(false);};
        initializing=false;
        ai.Reset(enabled);live.AI=enabled;
        Feedback(failed?"Không đọc được khóa đã lưu. Vui lòng nhập lại.":enabled==null?
            "Chưa kết nối. Khóa và văn bản sẽ được gửi trực tiếp tới dịch vụ đã chọn.":
            enabled.Name+" đang bật. Chỉ nhấn Lưu khi muốn đổi cấu hình.");
        AiState();
    }
    void SpeedMode(){
        bool manual=Radio("Speed3").IsChecked==true;
        foreach(var name in new[]{"Outside","AutoAi","OnlyAi"}){
            var control=Switch(name);
            if(manual)control.IsChecked=false;
            control.IsEnabled=!manual;
            control.Opacity=manual?0.48:1;
        }
        Box("Allowed").IsEnabled=Switch("Outside").IsChecked==true;
    }
    void ChangedDraft(){
        if(initializing)return;
        configVersion++;CancelTest();
        if(enabled!=null&&!aiPaused)SetAiPaused(true);
        Feedback(enabled==null?"Nhấn Kiểm tra để gửi câu mẫu, sau đó Lưu và bật AI.":"Đã tạm dừng AI. Nhấn Lưu và bật AI để dùng cấu hình mới.");
    }
    AiOptions Draft(){
        var draft=new AiOptions{
            Provider=provider,Key=Password.Password.Trim(),Model=Box("Model").Text.Trim(),
            OnlyAi=Switch("OnlyAi").IsChecked==true,Apps=Box("Allowed").Text.Trim(),Auto=Switch("AutoAi").IsChecked==true,
            Remember=Switch("Remember").IsChecked==true,Outside=Switch("Outside").IsChecked==true,
            Wait=Radio("Speed3").IsChecked==true?0:Radio("Speed0").IsChecked==true?500:Radio("Speed1").IsChecked==true?850:1500};
        string error=draft.Validate();
        if(error!=null){Feedback(error);return null;}
        return draft;
    }
    void CancelTest(){
        if(pinging!=null){pinging.Cancel();pinging=null;}
        Btn("Ping").IsEnabled=true;Btn("Ping").Content="Kiểm tra";
    }
    async void Ping(){
        var o=Draft();if(o==null)return;
        CancelTest();int rev=configVersion;
        var pending=pinging=new CancellationTokenSource();
        var token=pending.Token;
        Btn("Ping").IsEnabled=false;Btn("Ping").Content="Đang thử…";
        Feedback("Đang gửi câu mẫu tới "+o.Name+"…");
        try{
            var reply=await Task.Run(()=>ai.Check(o,"Tôi đnag học tiếng Việt.",token,true),token);
            if(token.IsCancellationRequested||rev!=configVersion||closed)return;
            Feedback(reply.Error??("Đã kết nối "+o.Name+"  ·  "+reply.Timing+". Nhấn Lưu và bật AI để dùng."));
        }catch(OperationCanceledException){}
        catch{if(!closed&&!token.IsCancellationRequested)Feedback("Không kiểm tra được. Hãy thử lại.");}
        finally{if(pinging==pending){pinging=null;Btn("Ping").IsEnabled=true;Btn("Ping").Content="Kiểm tra";}pending.Dispose();}
    }
    void SetAiPaused(bool pause){
        aiPaused=pause;live.AI=null;StopPending();ai.Reset(pause?null:enabled);
        live.AI=pause?null:enabled;
        AiState();
    }
    void StopPending(){
        Interlocked.Increment(ref live.Epoch);
        CancelEditor();ai.Purge();
    }
    void CloseAi(){
        closed=true;live.AI=null;CancelTest();StopPending();ai.Dispose();
    }
    bool OnlyMode{get{var o=live.AI;return o!=null&&o.OnlyAi;}}
    void AiState(string status=null){
        Btn("Correct").Visibility=Visible(!OnlyMode);
        Counts();
        bool on=enabled!=null&&!aiPaused&&live.Active;
        if(aiToggle!=null){aiToggle.Enabled=enabled!=null;aiToggle.Text=aiPaused?"Bật lại AI đã lưu":"Tạm dừng riêng AI";}
        Label("AiFoot").Text=(on?enabled.Name+"  ·  "+ai.Requests+" yêu cầu trong phiên":enabled==null?"Từ điển trên máy  ·  AI chưa bật":"AI đang tạm dừng");
        if(tray!=null)tray.Text=!live.Active?"Viết Đúng AI • Tạm dừng":on?"Viết Đúng AI • "+enabled.Name+(enabled.Outside?" • Nhiều ứng dụng":" • Trong app"):"Viết Đúng AI • Từ điển";
        Label("AiHeading").Text=enabled==null?"Đang dùng từ điển":!on?"AI tạm dừng":enabled.Name+(enabled.Outside?"  ·  Nhiều ứng dụng":"  ·  Trong app");
        Label("AiDetail").Text=status??(enabled==null?"Kết nối bằng API key để AI hiểu ngữ cảnh và kiểm tra cả câu.":!on?"Bật lại khi bạn muốn tiếp tục kiểm tra bằng AI.":
            enabled.Model+"  ·  "+(enabled.Wait==0?"Thủ công":enabled.Auto?"Tự sửa lỗi nhỏ":"Xem trước gợi ý")+"\nCtrl + Enter để kiểm tra đoạn đã chọn.");
        if(on&&enabled.OnlyAi)Label("Detail").Text=enabled.Outside?"Chỉ AI  ·  Nhấn Space rồi dừng gõ trong ứng dụng đã cho phép. Từ điển đang tắt.":"Chỉ AI  ·  Đang kiểm tra trong Viết Đúng. Bật quyền ở Kết nối AI để dùng trong ứng dụng khác.";
        else if(live.Active&&on)Label("Detail").Text=enabled.Wait==0?"Từ điển tự sửa khi nhấn Space. AI chỉ nhận văn bản khi bạn yêu cầu.":enabled.Outside?"Sửa nhanh bằng từ điển. AI kiểm tra câu sau phím cách ở ứng dụng đã cho phép.":"Từ điển sửa khi nhấn Space. AI chỉ kiểm tra câu trong ô soạn thảo bên dưới.";
        else Status();
    }
    void CancelEditor(){
        version++;idle.Stop();
        if(writing!=null){writing.Cancel();writing=null;Note("Đã hủy kiểm tra vì nội dung hoặc vị trí đã đổi.");}
        if(before!=null){
            before=after=null;Label("Before").Text=Label("After").Text="";
            Get<Grid>("Proposal").Visibility=Visibility.Collapsed;
            Get<StackPanel>("NormalPanel").Visibility=Visibility.Visible;
        }
    }
    int requestPos,requestSelection;
    async void AskEditor(bool manual){
        if(enabled==null||aiPaused){
            if(manual){Radio("AiTab").IsChecked=true;Feedback(enabled==null?"Nhập API key để kiểm tra câu bằng AI.":"Nhấn Lưu và bật AI để tiếp tục.");}
            return;
        }
        if(!live.Active){if(manual)Note("Hãy bật lại Tự sửa khi gõ trước khi dùng AI.");return;}
        if(!manual&&(delay.IsEnabled||!editor.IsKeyboardFocusWithin||!Window.IsActive||editor.SelectionLength!=0||Radio("HomeTab").IsChecked!=true))return;
        CancelEditor();
        string input,full=editor.Text;int offset;
        int pos=requestPos=editor.SelectionStart;requestSelection=editor.SelectionLength;
        if(manual){
            string raw=requestSelection>0?editor.SelectedText:full;
            offset=(requestSelection>0?pos:0)+raw.Length-raw.TrimStart().Length;
            input=raw.Trim();
            if(input.Length==0){Note("Hãy nhập một câu hoặc chọn Thử câu mẫu.");editor.Focus();return;}
            if(input.Length>2000){Note("Chọn một đoạn ngắn hơn, tối đa 2.000 ký tự.");return;}
        }else{
            if(pos==0||pos<full.Length&&!Char.IsWhiteSpace(full[pos]))return;
            string tmp=full.Substring(Math.Max(0,pos-220),Math.Min(pos,220));
            input=AiText.Sentence(tmp,live.Rules,enabled.OnlyAi);
            if(input==null){
                if(!String.IsNullOrWhiteSpace(tmp))Note(!enabled.OnlyAi&&Regex.Matches(tmp,@"[\p{L}\p{M}]+").Count<3?
                    "Dưới 3 từ. Bật Chỉ AI hoặc nhấn Ctrl + Enter.":"Chưa gửi AI. Kiểm tra độ dài, ngoại lệ hoặc nội dung nhạy cảm.");
                return;
            }
            offset=pos-(tmp.Length-tmp.TrimEnd().Length)-input.Length;
            if(offset<0||!full.Substring(offset,input.Length).Equals(input,StringComparison.Ordinal))return;
        }
        if(!AiText.CanSend(input,live.Rules)){Note("Không gửi AI vì có ngoại lệ, mã hoặc thông tin có thể nhạy cảm.");return;}
        int seq=version;
        var o=enabled;
        var pending=writing=new CancellationTokenSource();
        var token=pending.Token;
        Note(o.Name+" đang kiểm tra… Bạn có thể tiếp tục gõ.");
        try{
            var reply=await Task.Run(()=>ai.Check(o,input,token),token);
            if(closed||seq!=version||token.IsCancellationRequested||live.AI!=o||!live.Active||editor.Text!=full||editor.SelectionStart!=pos||editor.SelectionLength!=requestSelection)return;
            writing=null;
            AiState();
            if(reply.Error!=null){Note(reply.Error);return;}
            if(reply.Text==input){Note("AI không đề xuất thay đổi  ·  "+reply.Timing);return;}
            if(!AiText.CanSend(reply.Text,live.Rules)){Note("Đề xuất có nội dung bị chặn. Đã giữ nguyên.");return;}
            string accepted=!manual&&o.Auto&&editor.IsKeyboardFocusWithin?AiText.AutoText(input,reply.Text):null;
            if(accepted!=null&&AiText.CanSend(accepted,live.Rules)){
                start=offset;before=input;after=accepted;
                ApplyProposal();
            }else ShowProposal(offset,input,reply.Text,reply.Timing);
        }catch(OperationCanceledException){}
        catch{if(seq==version&&!closed)Note("Không kiểm tra được. Đã giữ nguyên chữ.");}
        finally{if(writing==pending)writing=null;pending.Dispose();}
    }
    void ShowProposal(int offset,string input,string answer,string timing){
        start=offset;before=input;after=answer;
        Label("Before").Text=input;
        Label("ProposedLabel").Text="AI đề xuất  ·  "+timing;
        var target=Label("After");target.Inlines.Clear();
        var old=Regex.Split(input,@"(\s+)");
        var words=Regex.Split(answer,@"(\s+)");
        if(words.Length==old.Length){
            for(int i=0;i<words.Length;i++){
                var piece=new Run(words[i]);
                if(old[i]!=words[i]){piece.FontWeight=FontWeights.Bold;piece.SetResourceReference(Run.ForegroundProperty,"clr006957");}
                target.Inlines.Add(piece);
            }
        }else target.Text=answer;
        Get<Grid>("Proposal").Visibility=Visibility.Visible;
        Get<StackPanel>("NormalPanel").Visibility=Visibility.Collapsed;
        Get<ScrollViewer>("ProposalScroll").ScrollToTop();
        Note("Xem đề xuất bên phải. Nhấn Esc để giữ nguyên.");
    }
    void ApplyProposal(){
        if(before==null||!live.Active||start<0||start+before.Length>editor.Text.Length||editor.Text.Substring(start,before.Length)!=before){
            CancelEditor();Note("Nội dung đã đổi. Vui lòng kiểm tra lại.");return;
        }
        string a=before,b=after;
        int at=start,caret=editor.SelectionLength>0?at+a.Length:editor.CaretIndex;
        if(editor.Text.Length-a.Length+b.Length>editor.MaxLength){Note("Đoạn sau khi sửa quá dài.");return;}
        programmatic=true;
        try{
            history.Push("editor",at,editor.Text.Substring(0,at),new Correction(at,a,b,"AI"),History.Tick());
            editor.Select(at,a.Length);editor.SelectedText=b;
            editor.Select(Math.Max(at+b.Length,caret+b.Length-a.Length),0);
            total++;learner.Clear();Counts();Clock();Note("Đã áp dụng AI. Bạn có 15 giây để hoàn tác.");editor.Focus();
        }finally{programmatic=false;CancelEditor();}
    }
}
}
