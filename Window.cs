using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

class MainWindow : Form {
    readonly List<Tv> tvs=Data.Tvs();
    List<Output> outputs=Audio.Outputs();
    readonly Settings cfg;
    readonly ListBox rows=new ListBox();
    readonly ComboBox mode=new ComboBox();
    readonly ComboBox target=new ComboBox(), editor=new ComboBox();
    readonly NumericUpDown step=new NumericUpDown();
    readonly TextBox ip=new TextBox(),mac=new TextBox();
    readonly CheckBox window=new CheckBox();
    readonly Label active=new Label(),status=new Label();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly Bridge bridge;
    bool quitting;
    static GroupBox Group(Control parent,string title,int x,int y,int width,int height){
        return Place(parent,new GroupBox{Text=title},x,y,width,height);
    }
    static T Place<T>(Control parent,T c,int x,int y,int w,int h) where T:Control {
        c.SetBounds(x,y,w,h);parent.Controls.Add(c);return c;
    }
    static Label LabelAt(Control p,string s,int x,int y,int w,int h) {
        return Place(p,new Label{Text=s,AutoEllipsis=true},x,y,w,h);
    }
    static Button ButtonAt(Control p,string s,int x,int y,int w,Action action,bool primary){
        var b=Place(p,new Button{Text=s,UseVisualStyleBackColor=true,FlatStyle=FlatStyle.System},x,y,w,28);
        b.Click+=(a,e)=>{try{action();}catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"LGTV Volume Companion",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};return b;
    }
    bool startHidden;
    protected override void SetVisibleCore(bool visible){
        if(startHidden && visible){
            startHidden=false;
            if(!IsHandleCreated) CreateHandle();
            visible=false;
        }
        base.SetVisibleCore(visible);
    }
    public MainWindow(bool background){
        startHidden=background;
        cfg=Data.Load(outputs,tvs);
        foreach(var paired in cfg.Paired){Companion.Register(paired);tvs.Add(paired.Display());}
        Font=SystemFonts.MessageBoxFont; Text="LGTV Volume Companion";
        Icon=new Icon(typeof(MainWindow),"Volume.ico");
        BackColor=SystemColors.Control;
        ClientSize=new Size(634,443); FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        var tabs=Place(this,new TabControl(),10,10,614,355);
        var links=new TabPage("Audio outputs"){BackColor=SystemColors.Control};
        var devices=new TabPage("TV devices"){BackColor=SystemColors.Control};
        tabs.TabPages.Add(links);tabs.TabPages.Add(devices);
        var mapping=Group(links,"Device assignment",8,6,588,192);
        var behavior=Group(links,"Volume control",8,205,588,102);
        LabelAt(mapping,"Windows playback device",10,21,278,18);
        Place(mapping,rows,10,42,308,105); rows.IntegralHeight=false;rows.HorizontalScrollbar=true;
        rows.SelectedIndexChanged+=(a,e)=>ShowLink();
        rows.Format+=(a,e)=>{var o=(Output)e.ListItem;string id;var t=cfg.Links.TryGetValue(o.Id,out id)?tvs.Find(v=>v.Id==id):null;
            e.Value=o.Name+(o.Active?"":" (disconnected)")+(t==null?"":"   →   "+t.Name);};rows.FormattingEnabled=true;
        LabelAt(mapping,"Linked TV",332,21,240,18);
        Place(mapping,target,332,42,244,28);target.DropDownStyle=ComboBoxStyle.DropDownList;
        target.Items.Add("None");target.Items.AddRange(tvs.ToArray());
        LabelAt(mapping,"Volume mode",332,77,244,18);
        Place(mapping,mode,332,98,244,28);mode.DropDownStyle=ComboBoxStyle.DropDownList;
        mode.Items.AddRange(new object[]{"TV at Windows limits","Always control TV"});
        target.SelectedIndexChanged+=(a,e)=>{mode.Enabled=target.SelectedItem is Tv;};
        ButtonAt(mapping,"Save assignment",332,153,122,SaveLink,true);
        ButtonAt(mapping,"Refresh devices",10,153,122,RefreshOutputs,false);
        Place(behavior,window,11,22,564,34);window.Text="Control TV volume in both directions for two seconds after reaching 100% in Windows.";
        window.Checked=cfg.Window;window.CheckedChanged+=(a,e)=>{
            if(cfg.Window==window.Checked)return;
            cfg.Window=window.Checked;
            try{Data.Save(Data.Local,cfg);bridge.Reset();Status("Two-second window "+(cfg.Window?"enabled.":"disabled."));}
            catch(Exception ex){cfg.Window=!cfg.Window;window.Checked=cfg.Window;Status(ex.Message);}
        };
        LabelAt(behavior,"Each volume step restarts the timer.",31,62,515,22);
        var network=Group(devices,"Device settings",8,6,588,185);
        var volume=Group(devices,"Volume settings",8,199,588,103);
        LabelAt(network,"Configured TV",11,22,160,20);
        Place(network,editor,192,19,379,28);editor.DropDownStyle=ComboBoxStyle.DropDownList;
        editor.Items.AddRange(tvs.ToArray());
        LabelAt(network,"IP address",11,59,160,20);Place(network,ip,192,55,379,24);
        LabelAt(network,"MAC addresses (comma-separated)",11,91,178,38);Place(network,mac,192,90,379,24);
        ButtonAt(network,"Pair direct TV...",11,141,140,PairDirect,false);
        ButtonAt(network,"Save addresses",192,141,150,SaveAddress,false);
        LabelAt(volume,"TV volume steps per wheel notch",11,34,205,30);
        Place(volume,step,223,31,75,28);step.Minimum=1;step.Maximum=100;
        ButtonAt(volume,"Save step size",315,29,116,SaveStep,true);
        var test=ButtonAt(network,"Test connection",353,141,130,delegate{},false);
        test.Click+=async (a,e)=>{
            var t=editor.SelectedItem as Tv;if(t==null)return;test.Enabled=false;
            try{int v=await System.Threading.Tasks.Task.Run(()=>Companion.Get(t.Id));Status(t.Name+" connected · TV volume "+v+" / 100");}
            catch(Exception ex){Status(t.Name+" · "+ex.GetBaseException().Message);}
            finally{test.Enabled=true;}
        };
        editor.SelectedIndexChanged+=(a,e)=>ShowTv();
        if(tvs.Count>0)editor.SelectedIndex=0;
        Place(this,active,15,374,608,22);
        Place(this,status,15,403,608,31);status.Text="Ready. Close the window to keep running in the notification area.";
        RefreshOutputs();
        menu.Items.Add("Open LGTV Volume Companion",null,(a,e)=>Restore());
        Startup.AddMenuItem(menu);
        menu.Items.Add("Exit",null,(a,e)=>{quitting=true;Close();});
        tray.Icon=Icon;tray.Text="LGTV Volume Companion";tray.ContextMenuStrip=menu;
        tray.DoubleClick+=(a,e)=>Restore();
        bridge=new Bridge(cfg,Status);tray.Visible=true;
        timer.Interval=90;timer.Tick+=(a,e)=>UpdateActive();timer.Start();UpdateActive();
    }
    void Restore(){Show();WindowState=FormWindowState.Normal;Activate();}
    void Status(string s){
        if(IsDisposed || Disposing)return;
        if(InvokeRequired){try{BeginInvoke((Action<string>)Status,s);}catch(InvalidOperationException){}return;}
        status.Text=s;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    void UpdateActive(){
        try{
            float v;string id=Audio.Current(out v);bridge.OnMaster(id,v,(GetAsyncKeyState(1)&0x8000)!=0);
            var o=outputs.Find(x=>x.Id==id);active.Text="Windows output: "+(o==null?"New audio output":o.Name)+"   ·   "+Math.Round(v*100)+" %";
        }catch(Exception){bridge.Observe(null);active.Text="No active audio output";}
    }
    void RefreshOutputs(){
        var old=rows.SelectedItem as Output;
        outputs=Audio.Outputs();rows.Items.Clear();
        foreach(var o in outputs.Where(o=>o.Active || cfg.Links.ContainsKey(o.Id)))rows.Items.Add(o);
        string current=null;try{float v;current=Audio.Current(out v);}catch(Exception){}
        rows.SelectedItem=rows.Items.Cast<Output>().FirstOrDefault(o=>o.Id==(old==null?current:old.Id));
        if(rows.SelectedIndex<0 && rows.Items.Count>0)rows.SelectedIndex=0;
    }
    void ShowLink(){
        var o=rows.SelectedItem as Output;string id;
        var t=o!=null && cfg.Links.TryGetValue(o.Id,out id)?tvs.Find(x=>x.Id==id):null;
        target.SelectedIndex=t==null?0:target.Items.IndexOf(t);
        mode.Enabled=t!=null;
        mode.SelectedIndex=o!=null && cfg.DirectOutputs.Contains(o.Id)?1:0;
    }
    void SaveLink(){
        var o=rows.SelectedItem as Output;if(o==null)return;
        var old=new Dictionary<string,string>(cfg.Links);var t=target.SelectedItem as Tv;
        var previousModes=new List<string>(cfg.DirectOutputs);
        cfg.DirectOutputs.Remove(o.Id);
        if(t!=null && mode.SelectedIndex==1)cfg.DirectOutputs.Add(o.Id);
        if(t==null)cfg.Links.Remove(o.Id);else cfg.Links[o.Id]=t.Id;
        try{Data.Save(Data.Local,cfg);}catch{cfg.Links=old;cfg.DirectOutputs=previousModes;throw;}
        bridge.Reset();RefreshOutputs();Status(o.Name+(t==null?" · Assignment removed.":" → "+t.Name+" saved."));
    }
    void PairDirect(){
        var source=editor.SelectedItem as Tv;
        using(var dialog=new PairDialog(source)){
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            var tv=dialog.Result;
            var previous=cfg.Paired;
            var existing=previous.Find(x=>x.Ip==tv.Ip);
            if(existing!=null)tv.Id=existing.Id;
            cfg.Paired=previous.Where(x=>x.Id!=tv.Id).ToList();
            cfg.Paired.Add(tv);
            try{Data.Save(Data.Local,cfg);}catch{cfg.Paired=previous;throw;}
            Companion.Register(tv);
            var old=tvs.Find(x=>x.Id==tv.Id);
            if(old!=null){tvs.Remove(old);editor.Items.Remove(old);target.Items.Remove(old);}
            var item=tv.Display();tvs.Add(item);editor.Items.Add(item);target.Items.Add(item);
            editor.SelectedItem=item;bridge.Reset();RefreshOutputs();
            Status("Paired. In Audio outputs, select "+item+" and click Save assignment.");
        }
    }
    void ShowTv(){
        var t=editor.SelectedItem as Tv;if(t==null)return;
        ip.Text=t.Ip;mac.Text=t.Macs;step.Value=cfg.Step(t.Id);
    }
    void SaveStep(){
        var t=editor.SelectedItem as Tv;if(t==null)return;
        var old=new Dictionary<string,int>(cfg.Steps);cfg.Steps[t.Id]=(int)step.Value;
        try{Data.Save(Data.Local,cfg);}catch{cfg.Steps=old;throw;}
        bridge.Reset();Status(t.Name+" · Step size "+step.Value+" saved.");
    }
    void SaveAddress(){
        var t=editor.SelectedItem as Tv;if(t==null)return;
        var direct=cfg.Paired.Find(x=>x.Id==t.Id);
        if(direct!=null){
            System.Net.IPAddress address;
            string addr=ip.Text.Trim(), macs=mac.Text.Trim().ToUpperInvariant().Replace('-',':');
            if(!System.Net.IPAddress.TryParse(addr,out address) || address.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork || address.ToString()!=addr)
                throw new ArgumentException("Enter a valid IPv4 address.");
            if(macs.Length!=0 && macs.Split(',').Any(m=>!System.Text.RegularExpressions.Regex.IsMatch(m.Trim(),@"^([0-9A-F]{2}:){5}[0-9A-F]{2}$")))
                throw new ArgumentException("Enter MAC addresses separated by commas.");
            var next=new PairedTv{Id=t.Id,Name=t.Name,Ip=addr,Macs=macs,Key=direct.Key,Certificate=direct.Certificate};
            int index=cfg.Paired.IndexOf(direct); cfg.Paired[index]=next;
            try{Data.Save(Data.Local,cfg);}catch{cfg.Paired[index]=direct;throw;}
            Companion.Register(next);t.Ip=addr;t.Macs=macs;bridge.Reset();ShowTv();Status("Direct TV addresses saved.");return;
        }
        Data.Address(t,ip.Text.Trim(),mac.Text.Trim());bridge.Reset();ShowTv();Status(t.Name+" · Device addresses saved in LGTV Companion.");
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(!quitting && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing){
        if(disposing){timer.Dispose();if(bridge!=null)bridge.Dispose();tray.Dispose();menu.Dispose();}
        base.Dispose(disposing);
    }
}
static class Program {
    [STAThread] static int Main(string[] args){
        Thread.CurrentThread.CurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture=Thread.CurrentThread.CurrentUICulture;
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{
            bool first;
            using(var mutex=new Mutex(true,@"Local\LGTVVolumeCompanion.Instance",out first)){
                if(!first){MessageBox.Show("Another instance is running. Open it from the notification area, or exit the previous version first.");return 1;}
                using(var form=new MainWindow(args.Contains("--background"))){
                    if(args.Contains("--check")){
                        form.Show(); Application.DoEvents();
                        if(Companion.RelativeCommands("Device1",-2)!="-request audio/volumeDown Device1 -request audio/volumeDown Device1" || Companion.RelativeCommands("Device2",1)!="-request audio/volumeUp Device2")return 5;
                        var legacy=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Settings>("{\"Window\":true}");
                        if(legacy.Paired==null || Data.Tvs(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).Count!=0)return 9;
                        if(legacy.DirectOutputs==null || legacy.DirectOutputs.Count!=0)return 6;
                        var slider=new MasterSlider();
                        if(slider.Sample(.25f,0,false)!=null || slider.Sample(1f,200,false)!=null ||
                           slider.Sample(.35f,300,true)!=null || slider.Sample(.35f,900,true)!=null ||
                           slider.Sample(.35f,920,false)!=35 || slider.Sample(1f,1200,false)!=null)return 8;
                        var g=new Gesture();
                        if(!g.Take("direct",.45f,1,1,false,true) || !g.Take("direct",.45f,-1,2,true,true) || g.Take("limits",.45f,1,3,true))return 7;
                        if(g.Take("a",.98f,1,1,true)||!g.Take("a",1,-1,1500,true)||!g.Take("a",1,1,3400,true)||!g.Take("a",1,-1,5350,true)||g.Take("a",1,-1,7350,true))return 2;
                        if(!g.Take("a",1,1,8000,false)||g.Take("a",1,-1,8001,false)||!g.Take("a",0,-1,8200,true))return 3;
                        g.Take("a",1,1,9000,true);if(g.Take("b",1,-1,9001,true))return 4;
                        Console.WriteLine("OK: UI, audio endpoint, volume hook, TV import and gesture timing.");return 0;
                    }
                    Application.Run(form);
                }
            }
            return 0;
        }catch(Exception ex){if(args.Contains("--check"))Console.WriteLine(ex.ToString());else MessageBox.Show(ex.Message,"LGTV Volume Companion");return 1;}
    }
}
