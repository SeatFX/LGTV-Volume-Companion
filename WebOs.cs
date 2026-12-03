using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

class PairedTv {
    public string Id, Name, Ip, Macs, Key, Certificate;
    public Tv Display(){return new Tv{Id=Id,Name=Name,Ip=Ip,Macs=Macs};}
}

sealed class WebOsSession : IDisposable {
    readonly PairedTv tv;
    TcpClient tcp;
    WebSocket socket;
    int serial;
    public WebOsSession(PairedTv tv){this.tv=tv;}
    static string Protect(string key){
        return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key),null,DataProtectionScope.CurrentUser));
    }
    static string Unprotect(string key){
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(key),null,DataProtectionScope.CurrentUser));
    }
    void Connect(bool pairing){
        if(socket!=null && socket.State==WebSocketState.Open)return;
        Close();
        string fingerprint=null;
        tcp=new TcpClient();
        var connect=tcp.ConnectAsync(IPAddress.Parse(tv.Ip),3001);
        if(!connect.Wait(4000))throw new IOException("TV connection timed out. Check the IP and power.");
        var tls=new SslStream(tcp.GetStream(),false,delegate(object sender,System.Security.Cryptography.X509Certificates.X509Certificate cert,System.Security.Cryptography.X509Certificates.X509Chain chain,SslPolicyErrors errors){
            if(cert==null)return false;
            using(var sha=SHA256.Create())fingerprint=Convert.ToBase64String(sha.ComputeHash(cert.GetRawCertData()));
            return pairing || fingerprint==tv.Certificate;
        });
        tls.ReadTimeout=5000;tls.WriteTimeout=5000;
        tls.AuthenticateAsClient(tv.Ip,null,SslProtocols.Tls12,false);
        byte[] nonce=new byte[16];
        using(var rng=RandomNumberGenerator.Create())rng.GetBytes(nonce);
        string key=Convert.ToBase64String(nonce);
        byte[] header=Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: "+tv.Ip+":3001\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: "+key+"\r\n\r\n");
        tls.Write(header,0,header.Length);
        string response;
        using(var bytes=new MemoryStream()){
            int tail=0;
            while(tail!=0x0d0a0d0a){
                int b=tls.ReadByte();
                if(b<0 || bytes.Length>=16384)throw new IOException("Invalid WebSocket handshake.");
                bytes.WriteByte((byte)b);tail=unchecked((tail<<8)|b);
            }
            response=Encoding.ASCII.GetString(bytes.ToArray());
        }
        string expected;
        using(var sha=SHA1.Create())expected=Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key+"258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        string[] lines=response.Split(new[]{"\r\n"},StringSplitOptions.None);
        if(!lines[0].StartsWith("HTTP/1.1 101 ") || !lines.Any(line=>{
            int pos=line.IndexOf(':');
            return pos>0 && line.Substring(0,pos).Equals("Sec-WebSocket-Accept",StringComparison.OrdinalIgnoreCase) && line.Substring(pos+1).Trim()==expected;
        }))throw new IOException("The device did not accept the WebSocket connection.");
        socket=WebSocket.CreateClientWebSocket(tls,null,4096,4096,TimeSpan.FromSeconds(20),false,WebSocket.CreateClientBuffer(4096,4096));
        var registration=new Dictionary<string,object>{
            {"pairingType","PROMPT"},{"forcePairing",false},
            {"manifest",new {manifestVersion=1,appVersion="1.0",permissions=new[]{"CONTROL_AUDIO"}}}
        };
        if(!pairing)registration["client-key"]=Unprotect(tv.Key);
        using(var timeout=new CancellationTokenSource(pairing?60000:5000)){
            Send(new {type="register",id="pair",payload=registration},timeout.Token);
            var payload=Reply("pair","registered",timeout.Token);
            if(pairing){
                object value;
                if(!payload.TryGetValue("client-key",out value) || string.IsNullOrEmpty(value as string))throw new IOException("TV did not return a pairing key.");
                tv.Key=Protect((string)value);tv.Certificate=fingerprint;
            }
        }
    }
    void Send(object message,CancellationToken cancel){
        byte[] data=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(message));
        socket.SendAsync(new ArraySegment<byte>(data),WebSocketMessageType.Text,true,cancel).GetAwaiter().GetResult();
    }
    Dictionary<string,object> Reply(string id,string type,CancellationToken cancel){
        var buffer=new byte[4096];
        while(true){
            using(var message=new MemoryStream()){
                WebSocketReceiveResult part;
                do {
                    part=socket.ReceiveAsync(new ArraySegment<byte>(buffer),cancel).GetAwaiter().GetResult();
                    if(part.MessageType!=WebSocketMessageType.Text || message.Length+part.Count>65536)throw new IOException("TV connection closed or returned an invalid response.");
                    message.Write(buffer,0,part.Count);
                } while(!part.EndOfMessage);
                var doc=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(message.ToArray()));
                object rid,kind,p;
                if(!doc.TryGetValue("id",out rid) || !Equals(rid,id) || !doc.TryGetValue("type",out kind))continue;
                if(Equals(kind,"error"))throw new IOException("TV rejected the request: "+(doc.ContainsKey("error")?doc["error"]:"unknown error"));
                if(!Equals(kind,type))continue;
                var payload=doc.TryGetValue("payload",out p)?p as Dictionary<string,object>:null;
                if(payload==null || (payload.ContainsKey("returnValue") && Equals(payload["returnValue"],false)))throw new IOException("TV reported an unsuccessful request.");
                return payload;
            }
        }
    }
    void Close(){
        if(socket!=null){socket.Dispose();socket=null;}
        if(tcp!=null){tcp.Close();tcp=null;}
    }
    public void Dispose(){lock(this)Close();}
    public void Pair(){lock(this){try{Connect(true);}catch{Close();throw;}}}
    Dictionary<string,object> Request(string method,object data){
        try {
            Connect(false);
            string id=(++serial).ToString();
            using(var timeout=new CancellationTokenSource(4500)){
                Send(new {id=id,type="request",uri="ssap://audio/"+method,payload=data},timeout.Token);
                return Reply(id,"response",timeout.Token);
            }
        }catch{Close();throw;}
    }
    public int Get(){lock(this)return Companion.VolumeFrom(Request("getVolume",new {}));}
    public void Adjust(int value,bool absolute){
        lock(this){
            if(absolute)Request("setVolume",new {volume=value});
            else for(int i=0;i<Math.Abs(value);i++)Request(value>0?"volumeUp":"volumeDown",new {});
        }
    }
}
