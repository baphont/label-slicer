using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Reflection;

internal static class Tea {
 internal static bool Light=Read();
 sealed class Option:RadioButton {
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.Clear(Tea.Card);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int y=(Height-14)/2;
        using(var pen=new Pen(Checked?Tea.Accent:Tea.Muted,1.5f))
            g.DrawEllipse(pen,2,y,14,14);
        if(Checked)using(var b=new SolidBrush(Tea.Accent))g.FillEllipse(b,5,y+3,8,8);
        TextRenderer.DrawText(g,Text,Font,new Rectangle(20,0,Width-20,Height),Tea.Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,Tea.Ink,Tea.Card);
    }
 }
 internal static Color Bg {get{return Light?C("FFF8EC"):C("0A1014");}}
 internal static Color Card {get{return Light?C("FFFDF8"):C("172E31");}}
 internal static Color Box {get{return Light?C("F5E5D1"):C("173E40");}}
 internal static Color Ink {get{return Light?C("48281D"):C("DAE7E8");}}
 internal static Color Accent {get{return Light?C("A13911"):C("4DDEC7");}}
 internal static Color Strong {get{return Light?C("BA4317"):C("4DDEC7");}}
 internal static Color Muted {get{return Light?C("765341"):C("8FA0A2");}}
 internal static Color OnStrong {get{return Light?Color.White:C("0A1014");}}
 static Color C(string hex){return Color.FromArgb(Convert.ToInt32(hex,16)|unchecked((int)0xff000000));}
 static bool Read(){try{return File.ReadAllText(Identity.Settings("appearance.txt")).Trim()=="light";}catch{return false;}}
 static Bitmap Mark(string name){
    using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
    using(var image=Image.FromStream(data)){
        var output=new Bitmap(132,20);
        using(var g=Graphics.FromImage(output)){
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(image,new Rectangle(0,0,132,20),0,0,image.Width,image.Height,GraphicsUnit.Pixel);
        }return output;
    }
 }
 static readonly Bitmap Day=Mark("light.png"),Night=Mark("dark.png");
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr wnd,int attr,ref int val,int size);
 sealed class Skin {
    public Panel bar;
    public Form form;
    public RadioButton day,night;
    public Button mark;
    public bool updating;
    public Dictionary<Control,Color[]> original=new Dictionary<Control,Color[]>();
    public void Capture(Control c){
        var button=c as Button;
        original[c]=button==null ? new[]{c.BackColor,c.ForeColor} : new[]{c.BackColor,c.ForeColor,
            button.FlatAppearance.MouseOverBackColor,button.FlatAppearance.MouseDownBackColor,
            button.FlatAppearance.BorderColor};
        if(c is NumericUpDown)return;
        foreach(Control child in c.Controls)Capture(child);
    }
    public void Apply(){
        updating=true;
        try {
            form.SuspendLayout();
            foreach(var entry in original){
                var c=entry.Key; if(c.IsDisposed)continue;
                var old=entry.Value[0];var fg=entry.Value[1];
                if(!Light){
                    c.BackColor=old;c.ForeColor=fg;
                    var button=c as Button;
                    if(button!=null){
                        button.FlatAppearance.MouseOverBackColor=entry.Value[2];
                        button.FlatAppearance.MouseDownBackColor=entry.Value[3];
                        button.FlatAppearance.BorderColor=entry.Value[4];
                        if(form is StockEditor && button.Tag is string)
                            button.BackColor=button.FlatAppearance.BorderSize>0?C("174845"):Bg;
                    }
                    continue;
                }
                bool primary=old.G>=185&&old.B>=155&&old.R<120;
                bool secondary=fg.G>=185&&fg.B>=155&&fg.R<120;
                bool faint=fg.R>=136&&fg.R<185&&fg.B>150;
                bool container=c is Panel||c is Form;
                if(c is Button){
                    var b=(Button)c;
                    b.BackColor=primary?Strong:Box;
                    b.ForeColor=primary?OnStrong:Ink;
                    b.FlatAppearance.MouseOverBackColor=primary?Accent:C("FFE0C7");
                    b.FlatAppearance.MouseDownBackColor=Strong;
                    b.FlatAppearance.BorderColor=Accent;
                }else{
                    if(c is Label||c is RadioButton||c is CheckBox)c.BackColor=Color.Transparent;
                    else if(container)c.BackColor=(old.R>=20?Card:Bg);
                    else c.BackColor=Card;
                    c.ForeColor=secondary?Accent:faint?Muted:Ink;
                }
            }
            bar.BackColor=Card;day.Checked=Light;night.Checked=!Light;
            mark.BackColor=Card;mark.Image=Light?Day:Night;
            night.ForeColor=day.ForeColor=Ink;
            night.BackColor=day.BackColor=Color.Transparent;
            var labels=form as LabelsForm;
            if(labels!=null)labels.RepaintTheme();
            if(form.IsHandleCreated){int dark=Light?0:1;DwmSetWindowAttribute(form.Handle,20,ref dark,4);}
            form.ResumeLayout();form.Invalidate(true);
        }finally{updating=false;}
    }
    public void Change(bool light){
        if(updating||Light==light)return;
        Light=light;
        try{File.WriteAllText(Identity.Settings("appearance.txt"),Light?"light":"dark");}catch(IOException){}catch(UnauthorizedAccessException){}
        foreach(var skin in live.ToArray())if(!skin.form.IsDisposed)skin.Apply();
    }
 }
 static List<Skin> live=new List<Skin>();
 public static void Add(Form form,int x,int y,int width,int height){
    var bar=new Panel{Name="teaBar",BackColor=Card};
    bar.SetBounds(x,y,width,height);bar.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
    if(x==0)bar.Anchor|=AnchorStyles.Left;
    var s=new Skin{form=form,bar=bar};
    s.night=new Option{Name="teaDark",Text=Ui.Dark,Cursor=Cursors.Hand,AutoSize=false};
    s.day=new Option{Name="teaLight",Text=Ui.Light,Cursor=Cursors.Hand,AutoSize=false};
    s.night.SetBounds(10,0,68,height);s.day.SetBounds(82,0,68,height);
    s.mark=new Button{Name="teaLink",Text="",AccessibleName="JC.WAAKU",Tag=Identity.Link,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
    s.mark.FlatAppearance.BorderSize=0;
    s.mark.SetBounds(width-156,2,146,height-4);s.mark.Anchor=AnchorStyles.Right|AnchorStyles.Top;
    s.mark.Click+=(o,e)=>{try{Process.Start(new ProcessStartInfo(Identity.Link){UseShellExecute=true});}catch(Exception){MessageBox.Show(form,Ui.LinkError,"JC.WAAKU");}};
    bar.Controls.AddRange(new Control[]{s.day,s.night,s.mark});form.Controls.Add(bar);bar.BringToFront();
    s.day.CheckedChanged+=(o,e)=>{if(s.day.Checked)s.Change(true);};
    s.night.CheckedChanged+=(o,e)=>{if(s.night.Checked)s.Change(false);};
    form.Shown+=(o,e)=>{s.Capture(form);live.Add(s);s.Apply();};
    form.Disposed+=(o,e)=>live.Remove(s);
 }
 public static void Dialog(Form form){
    int y=form.ClientSize.Height;
    form.ClientSize=new Size(form.ClientSize.Width,y+42);
    Add(form,0,y,form.ClientSize.Width,42);
 }
}
