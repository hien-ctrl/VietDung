using System;
using System.Runtime.InteropServices;
using System.Text;
namespace VietDung {
internal static class Native {
    [StructLayout(LayoutKind.Sequential)]struct GuiInfo{
        public int size,flags;public IntPtr active,focus,capture,menu,move,caret;public int l,t,r,b;
    }
    [DllImport("user32.dll")]static extern bool GetGUIThreadInfo(uint thread,ref GuiInfo data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder name,int length);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetStyle(IntPtr h,int index);
    [DllImport("user32.dll")]static extern bool IsWindowUnicode(IntPtr h);
    [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessageTimeout(IntPtr h,int m,IntPtr w,IntPtr l,int flags,uint ms,out IntPtr ret);
    public static IntPtr Focus(){
        var g=new GuiInfo{size=Marshal.SizeOf(typeof(GuiInfo))};
        return GetGUIThreadInfo(0,ref g)?g.focus:IntPtr.Zero;
    }
    public static bool IsEdit(IntPtr h){
        var name=new StringBuilder(128);
        if(h==IntPtr.Zero||GetClassName(h,name,name.Capacity)==0||!IsWindowUnicode(h))return false;
        var s=name.ToString().ToLowerInvariant();
        return s=="edit"||s.StartsWith("windowsforms10.edit.")||s.StartsWith("richedit")||s.StartsWith("windowsforms10.richedit");
    }
    static int Msg(IntPtr h,int m,int w,IntPtr l){
        IntPtr ret;
        if(SendMessageTimeout(h,m,new IntPtr(w),l,2,120,out ret)==IntPtr.Zero)throw new TimeoutException();
        return unchecked((int)ret.ToInt64());
    }
    static bool Editable(IntPtr h){
        return IsEdit(h)&&IsWindowEnabled(h)&&(GetStyle(h,-16)&0x820)==0&&Msg(h,0xd2,0,IntPtr.Zero)==0;
    }
    static bool Selection(IntPtr h,int a,int b){
        int sel=Msg(h,0xb0,0,IntPtr.Zero);
        return sel!=-1&&(sel&65535)==a&&((sel>>16)&65535)==b;
    }
    public static string Read(IntPtr h,out int caret){
        bool selected;
        return Read(h,out caret,false,out selected);
    }
    public static string Read(IntPtr h,out int caret,bool learning,out bool selected){
        selected=false;
        caret=-1;
        if(!Editable(h))return null;
        int sel=Msg(h,0xb0,0,IntPtr.Zero);
        if(sel==-1)return null;
        int from=sel&65535,to=(sel>>16)&65535;
        selected=from!=to;
        if(selected&&(!learning||to<from||to-from>33))return null;
        caret=to;
        int line=Msg(h,0xc9,caret,IntPtr.Zero);
        if(line<0)return null;
        int start=Msg(h,0xbb,line,IntPtr.Zero);
        int column=caret-start;
        if(start<0||column<1||column>4096)return null;
        IntPtr buf=Marshal.AllocHGlobal((column+2)*2);
        try{
            Marshal.WriteInt16(buf,(short)column);
            int length=Msg(h,0xc4,line,buf);
            if(length!=column)return null;
            int n=Math.Min(learning?104:220,length);
            string result=Marshal.PtrToStringUni(IntPtr.Add(buf,(length-n)*2),n);
            if(selected&&(to-from>n||!Learner.PossibleSelection(result.Substring(n-(to-from)))))return null;
            return result;
        }finally{Marshal.FreeHGlobal(buf);}
    }
    public static bool Replace(IntPtr h,int caret,Correction c,Func<bool> still){
        int a=caret-c.From.Length,check;
        var text=Read(h,out check);
        if(a<0||text==null||caret!=check||!text.EndsWith(c.From,StringComparison.Ordinal)||!still())return false;
        IntPtr ptr=Marshal.StringToHGlobalUni(c.To);
        try{
            Msg(h,0xb1,a,new IntPtr(caret));
            if(!Selection(h,a,caret))return false;
            if(!still()){
                if(Selection(h,a,caret))Msg(h,0xb1,caret,new IntPtr(caret));
                return false;
            }
            Msg(h,0xc2,1,ptr);
            return true;
        }finally{Marshal.FreeHGlobal(ptr);}
    }
}
}
