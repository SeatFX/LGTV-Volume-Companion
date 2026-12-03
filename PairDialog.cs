using System;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class PairDialog : Form {
    readonly TextBox nameBox=new TextBox(),ipBox=new TextBox();
    readonly Button pair=new Button();
    readonly Label state=new Label();
    bool busy;
    public PairedTv Result {get;private set;}
    public PairDialog(Tv source){
        Text="Pair LG TV directly"; Font=SystemFonts.MessageBoxFont;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
        StartPosition=FormStartPosition.CenterParent;ClientSize=new Size(400,199);
        Add(new Label{Text="TV name"},14,14,100,22);
        Add(nameBox,126,12,255,25);
        Add(new Label{Text="TV IPv4 address"},14,50,110,22);
        Add(ipBox,126,48,255,25);
        nameBox.Text=source==null?"LG TV":source.Name;
        ipBox.Text=source==null?"":source.Ip;
        state.Text="Turn on the TV. Select Pair, then allow the connection on its screen.";
        Add(state,14,87,366,62);
        pair.Text="Pair"; Add(pair,280,155,100,29); AcceptButton=pair;
        pair.Click+=async (sender,e)=>{
            IPAddress ip;
            if(string.IsNullOrWhiteSpace(nameBox.Text) || !IPAddress.TryParse(ipBox.Text.Trim(),out ip) ||
               ip.AddressFamily!=AddressFamily.InterNetwork || ip.ToString()!=ipBox.Text.Trim()){
                state.Text="Enter a TV name and a valid IPv4 address.";return;
            }
            var tv=new PairedTv{Id="webos-"+Guid.NewGuid().ToString("N"),
                Name=nameBox.Text.Trim(),Ip=ip.ToString(),Macs=source==null?"":source.Macs};
            busy=true;pair.Enabled=false;nameBox.Enabled=ipBox.Enabled=false;
            state.Text="Waiting for approval on the TV (up to 60 seconds)…";
            try{
                await Task.Run(delegate{using(var session=new WebOsSession(tv))session.Pair();});
                Result=tv;busy=false;DialogResult=DialogResult.OK;
            }catch(Exception ex){state.Text=ex.GetBaseException().Message;}
            finally{busy=false;pair.Enabled=nameBox.Enabled=ipBox.Enabled=true;}
        };
        FormClosing+=(sender,e)=>{if(busy && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
    }
    void Add(Control control,int x,int y,int w,int h){control.SetBounds(x,y,w,h);Controls.Add(control);}
}
