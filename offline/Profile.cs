using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VietDung {
public class Entry {
    public string From{get;set;}
    public string To{get;set;}
    public int Manual{get;set;}
    public int Reverted{get;set;}
    public int Applied{get;set;}
    public bool Dismissed{get;set;}
    public bool Ready{get{return !Dismissed&&(Manual>=2||Reverted>=2);}}
    public bool Refusal{get{return Reverted>=2&&Reverted>=Manual;}}
    public string Summary{get{
        if(Dismissed)return "Đã xử lý";
        if(Refusal||Reverted>0&&Manual==0)return "Hoàn tác "+Reverted+(Reverted<=2?"/2":" lần");
        if(Manual>0)return "Bạn sửa "+Manual+(Manual<=2?"/2":" lần");
        return "App sửa "+Applied+" lần";
    }}
    public string Details{get{return "Bạn sửa "+Manual+" lần  ·  App sửa "+Applied+" lần  ·  Hoàn tác "+Reverted+" lần";}}
    public string Caption{get{return Refusal?"Giữ nguyên":"Ghi nhớ";}}
}
public sealed class Settings {
    public bool Typos=true,Shortcuts=true,Accents=true,Word=true,Browser=true,Others=true,English=true,Context=true,Learn=true,Dark=false,Chat=true,Code=true;
    public bool UseL=true;
    public readonly List<Rule> Custom=new List<Rule>();
    public readonly HashSet<string> Exceptions=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public readonly HashSet<string> Apps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public readonly List<Entry> Stats=new List<Entry>();
    public string FilePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VietDung","ho-so-1.2.tsv");
    public static readonly string[] Fields={"Typos","Shortcuts","Accents","Word","Browser","Others","English","Context","Learn","Dark","Chat","Code","UseL"};
    public static string Clean(string value){return Regex.Replace(value.Trim().Normalize(),@"\s+"," ");}
    public static bool GoodName(string w){return w.Length<=48&&Regex.IsMatch(w,@"^[\p{L}\p{M}]+(?: [\p{L}\p{M}]+){0,3}$");}
    public static string App(string w){
        string a=Regex.Replace(w.Trim(),@"(?i)\.exe$","").ToLowerInvariant();
        return Regex.IsMatch(a,@"^[\p{L}\p{N}_.\- ]{1,70}$")?a:"";
    }
    public void Add(string a,string b){
        Custom.RemoveAll(r=>string.Equals(r.From,a,StringComparison.OrdinalIgnoreCase));
        Custom.Insert(0,new Rule(a,b,"Từ điển riêng"));Exceptions.Remove(a);
        foreach(var v in Stats)if(v.From.Equals(a,StringComparison.OrdinalIgnoreCase))v.Dismissed=true;
    }
    public void Exclude(string a){
        Exceptions.Add(a);
        foreach(var v in Stats)if(v.From.Equals(a,StringComparison.OrdinalIgnoreCase))v.Dismissed=true;
    }
    public Entry Observe(string a,string b,int what){
        if(!Learn)return null;
        a=a.Trim().Normalize().ToLowerInvariant();b=b.Trim().Normalize().ToLowerInvariant();
        if(!Engine.Valid(a,b)||Exceptions.Contains(a)||Exceptions.Contains(b))return null;
        var e=Stats.FirstOrDefault(v=>v.From==a&&v.To==b);
        if(e==null){
            if(Stats.Count>=1200)Stats.RemoveAt(Stats.Count-1);
            e=new Entry{From=a,To=b};Stats.Insert(0,e);
        }else{Stats.Remove(e);Stats.Insert(0,e);}
        if(what==0)e.Manual++;else if(what==1)e.Applied++;else e.Reverted++;
        return e;
    }
    public void Load(){
        if(File.Exists(FilePath)){Read(FilePath,false);return;}
        string legacy=Path.Combine(Path.GetDirectoryName(FilePath),"ho-so-1.1.tsv");
        if(File.Exists(legacy)){
            Read(legacy,false);
            // New release starts with every supported group enabled. Keep individual exclusions.
            Word=Browser=Chat=Others=true;
            return;
        }
        string old=Path.Combine(Path.GetDirectoryName(FilePath),"tuychon.txt");
        if(File.Exists(old))foreach(string l in File.ReadAllLines(old,Encoding.UTF8)){
            string[] r=l.Split('\t');
            if(r.Length==2&&Engine.Valid(r[0],r[1]))Add(r[0],r[1]);
            if(l.Length==7&&l.StartsWith("@")){
                Typos=l[1]=='1';Word=Browser=Chat=Others=true;
            }
        }
    }
    static int Number(string s){int n;return int.TryParse(s,out n)?Math.Min(999999,Math.Max(0,n)):0;}
    public void Read(string file,bool merge){
        if(new FileInfo(file).Length>3000000)throw new InvalidDataException("Tệp lớn hơn 3 MB.");
        var rows=File.ReadAllLines(file,Encoding.UTF8);
        if(rows.Length==0||(rows[0]!="VietDung-1.1"&&rows[0]!="VietDung-1.2"&&rows[0]!="VietDung-2.0"))throw new InvalidDataException("Hãy chọn bản sao TSV của Viết Đúng 1.1, 1.2 hoặc 2.0.");
        foreach(var line in rows.Skip(1).Take(15000)){
            var p=line.Split('\t');
            if(p.Length<2)continue;
            if(!merge&&p[0]=="flags"&&p[1].Length==Fields.Length)
                for(int i=0;i<Fields.Length;i++)typeof(Settings).GetField(Fields[i]).SetValue(this,p[1][i]=='1');
            if(p[0]=="name"&&GoodName(p[1]))Exceptions.Add(p[1]);
            if(p[0]=="app"&&App(p[1])!="")Apps.Add(App(p[1]));
            if(p.Length<3||!Engine.Valid(p[1],p[2]))continue;
            if(p[0]=="rule"&&!Custom.Any(r=>r.From.Equals(p[1],StringComparison.OrdinalIgnoreCase)))Custom.Add(new Rule(p[1],p[2],"Từ điển riêng"));
            if(p[0]=="log"&&p.Length==7){
                string a=p[1].Normalize().ToLowerInvariant(),b=p[2].Normalize().ToLowerInvariant();
                var item=Stats.FirstOrDefault(t=>t.From==a&&t.To==b);
                if(item==null){
                    if(Stats.Count>=1200)continue;
                    item=new Entry{From=a,To=b};Stats.Add(item);
                }
                // A backup is a snapshot. Importing it twice must not create two edits.
                item.Manual=Math.Max(item.Manual,Number(p[3]));
                item.Applied=Math.Max(item.Applied,Number(p[4]));
                item.Reverted=Math.Max(item.Reverted,Number(p[5]));
                item.Dismissed=item.Dismissed||p[6]=="1"||Exceptions.Contains(a);
            }
        }
    }
    public void Save(){Write(FilePath,false);}
    public void Write(string file,bool backup){
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var lines=new List<string>{"VietDung-1.2"};
        if(!backup){
            lines.Add("flags\t"+String.Concat(Fields.Select(v=>(bool)typeof(Settings).GetField(v).GetValue(this)?"1":"0")));
        }
        lines.AddRange(Custom.Select(r=>"rule\t"+r.From+"\t"+r.To));
        lines.AddRange(Apps.Select(a=>"app\t"+a));
        lines.AddRange(Exceptions.Select(a=>"name\t"+a));
        lines.AddRange(Stats.Select(e=>String.Join("\t",new[]{"log",e.From,e.To,e.Manual.ToString(),e.Applied.ToString(),e.Reverted.ToString(),e.Dismissed?"1":"0"})));
        var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllLines(temp,lines,Encoding.UTF8);
            if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
internal static class Startup {
    static string Link{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"VietDung-1.2.lnk");}}
    static string Executable{get{return System.Reflection.Assembly.GetExecutingAssembly().Location;}}
    public static bool Exists(){return File.Exists(Link);}
    public static void Change(bool on){
        if(!on&&!Exists())return;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=null;
        try{
            link=shell.CreateShortcut(Link);
            if(Exists()&&!String.Equals((string)link.Description,"Viết Đúng 1.2",StringComparison.Ordinal))
                throw new IOException("Đã có lối tắt khác cùng tên.");
            if(!on){File.Delete(Link);return;}
            link.TargetPath=Executable;
            link.Description="Viết Đúng 1.2";link.Arguments="--tray";
            link.WorkingDirectory=Path.GetDirectoryName(Executable);link.Save();
            if(!Exists())throw new IOException("Không tạo được lối tắt khởi động.");
        }finally{if(link!=null)Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);}
    }
}
}
