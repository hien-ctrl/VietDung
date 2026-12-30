using System;
using System.Threading;
using System.Runtime.InteropServices;
namespace VietDung {
public sealed partial class Live {
    // All edit detection lives on the existing worker. A sample cannot call Replace.
    Engine sampledRules;
    IntPtr sampleWindow,sampleField;
    uint sampleStamp;
    int sampleDue,samplePhase,lastPoll;
    bool sampling,settleSample,onlySelection,wasDeleting,wasSelecting;
    struct Point {public int X,Y;}
    [DllImport("user32.dll")]static extern bool GetCursorPos(out Point p);
    Point pointer;
    public Action<string> LearningState;
    string previousState;
    void NotifyLearning(string message){
        if(message==previousState)return;
        previousState=message;
        if(LearningState!=null)LearningState(message);
    }
    void ResetSampling(){
        learner.Clear();samplePhase=0;sampleWindow=sampleField=IntPtr.Zero;
        sampleStamp=0;wasDeleting=wasSelecting=false;sampledRules=null;
        GetCursorPos(out pointer);
    }
    internal bool LearnSample(string id,string text,int caret,bool selected){
        if(!Active||!Rules.Learn||String.IsNullOrEmpty(text)||(onlySelection&&!selected))return false;
        var result=learner.Sample(Rules,id,text,caret,History.Tick(),settleSample,selected);
        if(result!=null&&Observe!=null)Observe(result.From,result.To,0);
        return true;
    }
    // Observe only editing gestures, selected words and one short pause after input.
    // Mouse motion alone never starts inspection. No typed characters are intercepted.
    void PollEdits(int now){
        if(sampledRules==null||sampledRules!=Rules)return;
        if(!sampledRules.Learn)return;
        bool del=Down(8)||Down(46);
        bool selecting=Down(1)||Down(16)||Down(17);
        bool justSelected=wasSelecting&&!selecting;
        bool deleting=del&&!wasDeleting;
        wasSelecting=selecting;wasDeleting=del;
        if(!deleting&&!justSelected&&unchecked((uint)(now-lastPoll))<45)return;
        lastPoll=now;
        uint stamp=Last();
        if(stamp==0)return;
        IntPtr window=GetForegroundWindow();
        if(window==IntPtr.Zero)return;
        if(sampleWindow!=IntPtr.Zero&&window!=sampleWindow){learner.Clear();samplePhase=0;}
        if(stamp!=sampleStamp||deleting||justSelected){
            sampleStamp=stamp;
            Point p;bool moved=GetCursorPos(out p)&&(p.X!=pointer.X||p.Y!=pointer.Y);pointer=p;
            if(moved&&!justSelected&&!deleting&&!del){
                if(samplePhase>0)sampleDue=unchecked(now+175);
                return;
            }
            if(selecting){samplePhase=0;return;}
            IntPtr focus=Native.Focus();
            if(sampleField!=IntPtr.Zero&&sampleField!=focus)learner.Clear();
            sampleWindow=window;sampleField=focus;
            if(del)learner.MarkEdit();
            samplePhase=justSelected?3:1;
            sampleDue=unchecked(now+(justSelected?30:235));
        }
        if(samplePhase==0||unchecked(now-sampleDue)<0||del||Busy())return;
        if(window!=sampleWindow||Native.Focus()!=sampleField||!Active||Rules!=sampledRules){
            samplePhase=0;learner.Clear();return;
        }
        onlySelection=samplePhase==3;settleSample=samplePhase==2;samplePhase=0;
        sampling=true;
        try{
            bool ok=Attempt(window,sampleField,stamp,false,false);
            if(!ok&&!onlySelection){
                int pid;GetWindowThreadProcessId(window,out pid);
                if(pid!=self&&pid>0&&learner.Editing)NotifyLearning("Chưa đọc được từ đã sửa. Bạn có thể nhập cặp từ ở dưới.");
            }
            if(ok&&!onlySelection){
                NotifyLearning("Đã nhận diện ô nhập. Sửa từ tại chỗ rồi nhấn Space hoặc dừng gõ.");
                if(!settleSample){
                    samplePhase=2;sampleDue=unchecked(now+620);
                }
            }
        }finally{sampling=false;onlySelection=false;settleSample=false;}
    }
}
}
