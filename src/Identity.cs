using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("Label Slicer")]
[assembly: AssemblyProduct("Label Slicer")]
[assembly: AssemblyCompany("jc.work")]
[assembly: AssemblyCopyright("Copyright 2026 jc.work")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]
internal static class Identity {
    internal static string TestHome = null;
    public const string Link="https://link.jc-factory.net/";
    public static string Settings(string name) {
        var dir=TestHome ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                             "jc.work","LabelSlicer");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir,name);
    }
    public static bool Confirm(IWin32Window owner,string device,int count,Stock paper) {
        return MessageBox.Show(owner,device+"\n"+paper.Title+"　共 "+count+" 張\n"+paper.Detail+"\n\n確認送印？",
            "列印確認",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)==DialogResult.OK;
    }
    public static void Footer(Control parent,int x,int y,int width,int height,bool anchor=true) {
        var link=new LinkLabel {
            Text=width>240?"jc.work   ·   link.jc-factory.net  ↗":"jc.work   ↗",
            AccessibleName="jc.work 連結頁", Tag=Link, TextAlign=ContentAlignment.MiddleCenter,
            Font=new Font("Segoe UI",10,FontStyle.Bold),
            BackColor=Color.FromArgb(23,46,49), LinkColor=Color.FromArgb(104,232,209),
            ActiveLinkColor=Color.White,VisitedLinkColor=Color.FromArgb(104,232,209),
            LinkBehavior=LinkBehavior.HoverUnderline, Cursor=Cursors.Hand
        };
        link.SetBounds(x,y,width,height);
        if(anchor) link.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
        link.LinkClicked+=(s,e)=>{
            try { Process.Start(new ProcessStartInfo(Link){ UseShellExecute=true }); }
            catch { MessageBox.Show(parent,Link,"jc.work"); }
        };
        parent.Controls.Add(link);
    }

    // A paper tag with a fold and two small registration lines.
    public static void Paint(Graphics g,float x,float y,float side) {
        var old=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(side/40,side/40);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var fill=new SolidBrush(Color.FromArgb(77,222,199)))
        using(var ink=new Pen(Color.FromArgb(14,30,34),3)) {
            g.FillPolygon(fill,new[]{new Point(3,2),new Point(25,2),new Point(37,14),
                                     new Point(37,38),new Point(3,38)});
            g.DrawLines(ink,new[]{new Point(24,2),new Point(24,15),new Point(37,15)});
            g.DrawLine(ink,10,23,30,23);g.DrawLine(ink,10,30,23,30);
        }
        g.Restore(old);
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
