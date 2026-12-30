using System.Collections.Generic;
using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class IconMaker {
 [STAThread] static void Main(){
    var icons=new Dictionary<int,byte[]>();
    foreach(int n in new int[]{16,20,24,32,40,48,64,128,256}){
        var v=new DrawingVisual();
        using(var g=v.RenderOpen()){
            g.PushTransform(new ScaleTransform(n/64.0,n/64.0));
            g.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(8,142,121),Color.FromRgb(8,71,80),65),null,new System.Windows.Rect(0,0,64,64),15,15);
            g.DrawGeometry(Brushes.White,null,Geometry.Parse("M10,32 Q8,30 11,27 L14,24 Q16,22 18,24 L27,33 L46,13 Q48,11 50,13 L54,17 Q56,19 54,21 L30,46 Q27,49 24,46 Z"));
            g.DrawGeometry(new SolidColorBrush(Color.FromRgb(161,246,192)),null,Geometry.Parse("M47,32 Q48,42 58,43 Q48,44 47,54 Q46,44 36,43 Q46,42 47,32 Z"));
            g.Pop();
        }
        var bmp=new RenderTargetBitmap(n,n,96,96,PixelFormats.Pbgra32);bmp.Render(v);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var ms=new MemoryStream()){png.Save(ms);icons.Add(n,ms.ToArray());}
    }
    using(var f=new BinaryWriter(File.Create("VietDung.ico"))){
        f.Write((short)0);f.Write((short)1);f.Write((short)icons.Count);
        int pos=6+16*icons.Count;
        foreach(var p in icons){
            f.Write((byte)p.Key);f.Write((byte)p.Key);f.Write((short)0);f.Write((short)1);f.Write((short)32);
            f.Write(p.Value.Length);f.Write(pos);pos+=p.Value.Length;
        }
        foreach(var p in icons)f.Write(p.Value);
    }
 }
}
