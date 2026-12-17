using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;

// The existing toolbar doubles as a caption. No global hooks: the filter belongs
// to this window's UI thread, and ignores every other form and owned dialog.
internal class WindowFrame : Form, IMessageFilter {
    internal readonly Button CloseButton=new CloseGlyph();
    internal const int LeftEdge=1,RightEdge=2,TopEdge=4,BottomEdge=8;
    bool sizable,filterActive;
    int headerHeight,resizeEdges;
    bool waitingForDrag;
    Point dragClient;
    Point origin;
    Rectangle initial;
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);

    internal WindowFrame(){
        FormBorderStyle=FormBorderStyle.None;
        CloseButton.Name="windowClose";
        CloseButton.AccessibleName=Ui.Close;
        CloseButton.AccessibleDescription=Ui.CloseHint;
        CloseButton.Anchor=AnchorStyles.Right|AnchorStyles.Top;
        CloseButton.Click+=(s,e)=>Close();
    }
    protected void Toolbar(Control parent,int top,int right,int height,bool canResize){
        headerHeight=height;
        sizable=canResize;
        MaximizeBox=sizable;
        CloseButton.SetBounds(parent.ClientSize.Width-right-40,top,40,38);
        parent.Controls.Add(CloseButton);
        CloseButton.BringToFront();
    }
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        if(!filterActive){Application.AddMessageFilter(this);filterActive=true;}
    }
    protected override void OnHandleDestroyed(EventArgs e){
        if(filterActive){Application.RemoveMessageFilter(this);filterActive=false;}
        base.OnHandleDestroyed(e);
    }
    internal int EdgeAt(Point p){
        if(!sizable || WindowState!=FormWindowState.Normal || !ClientRectangle.Contains(p))return 0;
        const int band=6;
        return (p.X<band?LeftEdge:p.X>=ClientSize.Width-band?RightEdge:0) |
               (p.Y<band?TopEdge:p.Y>=ClientSize.Height-band?BottomEdge:0);
    }
    internal bool IsGrip(Control c,Point p){
        return p.Y>=0 && p.Y<headerHeight && (c==this || c is Panel || (c is Label && !(c is LinkLabel)));
    }
    static Cursor CursorFor(int edge){
        switch(edge){
            case LeftEdge:case RightEdge:return Cursors.SizeWE;
            case TopEdge:case BottomEdge:return Cursors.SizeNS;
            case TopEdge|LeftEdge:case BottomEdge|RightEdge:return Cursors.SizeNWSE;
            default:return Cursors.SizeNESW;
        }
    }
    internal static Rectangle Stretch(Rectangle start,Point delta,int edges,Size minimum){
        int x=start.Left,y=start.Top,r=start.Right,b=start.Bottom;
        if((edges&LeftEdge)!=0)x=Math.Min(r-minimum.Width,x+delta.X);
        if((edges&TopEdge)!=0)y=Math.Min(b-minimum.Height,y+delta.Y);
        if((edges&RightEdge)!=0)r=Math.Max(x+minimum.Width,r+delta.X);
        if((edges&BottomEdge)!=0)b=Math.Max(y+minimum.Height,b+delta.Y);
        return Rectangle.FromLTRB(x,y,r,b);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture){resizeEdges=0;waitingForDrag=false;}
        base.OnMouseCaptureChanged(e);
    }
    internal void ToggleSize(){
        if(!sizable)return;
        if(WindowState==FormWindowState.Maximized)WindowState=FormWindowState.Normal;
        else{
            MaximizedBounds=Screen.FromControl(this).WorkingArea;
            WindowState=FormWindowState.Maximized;
        }
    }
    void MoveWindow(Point screen,Point client){
        if(WindowState==FormWindowState.Maximized){
            double x=client.X/(double)Math.Max(1,ClientSize.Width);
            WindowState=FormWindowState.Normal;
            Location=new Point(screen.X-(int)(Width*x),screen.Y-client.Y);
        }
        ReleaseCapture();
        var coords=new IntPtr(unchecked((screen.X&65535)|((screen.Y&65535)<<16)));
        SendMessage(Handle,0xA1,new IntPtr(2),coords); // WM_NCLBUTTONDOWN, HTCAPTION
    }
    void WindowMenu(Point p){
        var menu=new ContextMenuStrip();
        if(MinimizeBox)menu.Items.Add(Ui.Minimize,null,(o,e)=>WindowState=FormWindowState.Minimized);
        if(sizable)menu.Items.Add(WindowState==FormWindowState.Maximized?Ui.Restore:Ui.Maximize,null,(o,e)=>ToggleSize());
        menu.Items.Add(Ui.CloseMenu,null,(o,e)=>Close());
        menu.Closed+=(o,e)=>menu.Dispose();
        menu.Show(p);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keys){
        if(keys==(Keys.Alt|Keys.Space)){WindowMenu(PointToScreen(new Point(10,headerHeight)));return true;}
        return base.ProcessCmdKey(ref msg,keys);
    }
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
    static extern int GetWindowStyle(IntPtr window,int index);
    internal bool HasClientFrame(){
        return IsHandleCreated && (GetWindowStyle(Handle,-16)&0x00C00000)==0
               && Size==ClientSize && PointToScreen(Point.Empty)==Location
               && CloseButton.Visible && !CloseButton.Bounds.IsEmpty;
    }
    internal static int VerifyLaunch(){
        using(var app=new LabelsForm(new string[0])){
            int code=21;
            app.Opacity=0;
            app.StartPosition=FormStartPosition.Manual;
            app.Location=new Point(-20000,-20000);
            app.Shown+=(sender,args)=>app.BeginInvoke((Action)(()=>{
                code=app.HasClientFrame()?0:22;
                app.CloseButton.PerformClick();
                if(!app.IsDisposed && app.Visible){code=23;app.Close();}
            }));
            Application.Run(app);
            return code;
        }
    }
    public bool PreFilterMessage(ref Message msg){
        const int Move=0x200,Down=0x201,Up=0x202,Dbl=0x203,RightUp=0x205;
        if(!Visible || !Enabled || IsDisposed || (msg.Msg!=Move && msg.Msg!=Down && msg.Msg!=Up && msg.Msg!=Dbl && msg.Msg!=RightUp))return false;
        var c=Control.FromHandle(msg.HWnd);
        if(c==null || c.FindForm()!=this)return false;
        var screen=Cursor.Position;
        var p=PointToClient(screen);
        if(waitingForDrag && Capture){
            if(msg.Msg==Up){Capture=false;return true;}
            if(msg.Msg==Move){
                var size=SystemInformation.DragSize;
                if(Math.Abs(screen.X-origin.X)*2>=size.Width || Math.Abs(screen.Y-origin.Y)*2>=size.Height){
                    Capture=false;
                    MoveWindow(screen,dragClient);
                }
                return true;
            }
        }
        if(resizeEdges!=0 && Capture){
            if(msg.Msg==Up){Capture=false;return true;}
            if(msg.Msg==Move){
                Cursor.Current=CursorFor(resizeEdges);
                Bounds=Stretch(initial,new Point(screen.X-origin.X,screen.Y-origin.Y),resizeEdges,MinimumSize);
                return true;
            }
        }
        int edge=EdgeAt(p);
        if(edge!=0){
            if(msg.Msg==Move && MouseButtons==MouseButtons.None){Cursor.Current=CursorFor(edge);return true;}
            if(msg.Msg==Down){origin=screen;initial=Bounds;resizeEdges=edge;Capture=true;return true;}
            return false;
        }
        if(!IsGrip(c,p))return false;
        if(msg.Msg==Dbl){ToggleSize();return true;}
        if(msg.Msg==Down){origin=screen;dragClient=p;waitingForDrag=true;Capture=true;return true;}
        if(msg.Msg==RightUp){WindowMenu(screen);return true;}
        return false;
    }
    sealed class CloseGlyph:Button {
        bool hot;
        public CloseGlyph(){
            Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;
            FlatAppearance.BorderSize=0;TabStop=true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint,true);
        }
        protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            var fill=hot?Color.FromArgb(185,54,49):Parent.BackColor;
            g.Clear(fill);
            var line=hot?Color.White:Tea.Ink;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int x=Width/2,y=Height/2;
            using(var pen=new Pen(line,2f)){
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawLine(pen,x-6,y-6,x+6,y+6);
                g.DrawLine(pen,x+6,y-6,x-6,y+6);
            }
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-3,-3),line,fill);
        }
    }
}
