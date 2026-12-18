using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("Label Slicer")]
[assembly: AssemblyProduct("Label Slicer")]
[assembly: AssemblyCompany("JC.WAAKU")]
[assembly: AssemblyCopyright("Copyright 2026 JC.WAAKU")]
[assembly: AssemblyVersion("1.4.1.0")]
[assembly: AssemblyFileVersion("1.4.1.0")]
internal static class Identity {
    internal static string TestHome = null;
    public const string Link="https://link.jc-factory.net/";
    public static string Settings(string name) {
        var dir=TestHome ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                             "jc.work","LabelSlicer");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir,name);
    }
    public static bool Confirm(IWin32Window owner,string device,int count,Stock paper,string detail=null) {
        return MessageBox.Show(owner,device+"\n"+paper.Title+Ui.Total+Ui.Sheets(count)+"\n"+(detail??paper.Detail)+Ui.Confirm,
            Ui.ConfirmTitle,MessageBoxButtons.OKCancel,MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)==DialogResult.OK;
    }
    // Match the executable icon even when the executable is moved.
    public static void Paint(Graphics g,float x,float y,float side) {
        using(var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)){
            if(icon!=null) g.DrawIcon(icon,Rectangle.Round(new RectangleF(x,y,side,side)));
        }
    }
    public static Bitmap Sample() {
        var b=new Bitmap(800,800);
        using(var g=Graphics.FromImage(b))
        using(var pen=new Pen(Color.Black,26)) {
            g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;
            g.DrawPolygon(pen,new[]{new Point(400,60),new Point(700,225),new Point(700,570),
                                   new Point(400,740),new Point(100,570),new Point(100,225)});
            g.DrawLines(pen,new[]{new Point(100,225),new Point(400,390),new Point(700,225)});
            g.DrawLine(pen,400,390,400,740);g.DrawLine(pen,250,142,550,307);
            g.DrawLine(pen,550,307,550,423);
        }
        return b;
    }
}
