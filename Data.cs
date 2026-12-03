using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

class Settings {
    public Dictionary<string,string> Links { get; set; }
    public Dictionary<string,int> Steps { get; set; }
    public List<string> DirectOutputs { get; set; }
    public List<PairedTv> Paired { get; set; }
    public bool Window { get; set; }
    public Settings(){ Paired=new List<PairedTv>(); DirectOutputs=new List<string>(); Links=new Dictionary<string,string>(); Steps=new Dictionary<string,int>(); Window=true; }
    public int Step(string tv){ return Steps.ContainsKey(tv) ? Math.Max(1,Math.Min(100,Steps[tv])) : 1; }
}
class Tv {
    public string Id, Name, Ip, Macs;
    public override string ToString(){return Name+(Id.StartsWith("webos-")?" (direct)":" (Companion)");}
}
static class Data {
    public static readonly string Config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"LGTV Companion\config.json");
    public static readonly string Local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"VolumeLink\settings.json");
    static Dictionary<string,object> Parse(string path){return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(path));}
    static string Macs(Dictionary<string,object> item){return string.Join(", ", ((IEnumerable)item["MAC"]).Cast<object>().Select(Convert.ToString));}
    public static List<Tv> Tvs(string path=null){
        path=path??Config;
        if(!File.Exists(path))return new List<Tv>();
        return Parse(path).Where(p=>Regex.IsMatch(p.Key,@"^Device[0-9]+$")).Select(p=>{
            var d=(Dictionary<string,object>)p.Value;
            return new Tv{Id=p.Key,Name=(string)d["Name"],Ip=(string)d["IP"],Macs=Macs(d)};
        }).ToList();
    }
    public static void Save(string path,object data){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=Path.Combine(Path.GetDirectoryName(path),Path.GetRandomFileName());
        try {
            File.WriteAllText(temp,new JavaScriptSerializer().Serialize(data),new UTF8Encoding(false));
            if(File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path);
        } finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    public static void Address(Tv tv,string ip,string macs){
        IPAddress parsed;
        if(!Regex.IsMatch(ip,@"^\d{1,3}(\.\d{1,3}){3}$") || !IPAddress.TryParse(ip,out parsed) || parsed.ToString()!=ip) throw new Exception("Enter a valid IPv4 address.");
        var list=macs.Split(',').Select(s=>s.Trim().Replace('-',':').ToUpperInvariant()).ToArray();
        if(list.Any(s=>!Regex.IsMatch(s,@"^([0-9A-F]{2}:){5}[0-9A-F]{2}$"))) throw new Exception("Enter MAC addresses as AA:BB:CC:DD:EE:FF, separated by commas.");
        var config=Parse(Config);
        var item=(Dictionary<string,object>)config[tv.Id];
        if((string)item["Name"]!=tv.Name || (string)item["IP"]!=tv.Ip || Macs(item)!=tv.Macs) throw new Exception("This device was changed in LGTV Companion. Restart the app to reload it.");
        item["IP"]=ip; item["MAC"]=list;
        Save(Config,config);
        tv.Ip=ip; tv.Macs=string.Join(", ",list);
    }
    public static Settings Load(List<Output> outputs,List<Tv> tvs){
        if(File.Exists(Local)) return new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(Local));
        var s=new Settings();
        foreach(var o in outputs.Where(x=>x.Active)){
            var matches=tvs.Where(t=>string.Equals(t.Name,o.Name,StringComparison.OrdinalIgnoreCase)).ToList();
            if(matches.Count==1) s.Links[o.Id]=matches[0].Id;
        }
        return s;
    }
}
static class Companion {
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,WebOsSession> sessions=new System.Collections.Concurrent.ConcurrentDictionary<string,WebOsSession>();
    public static void Register(PairedTv tv){
        var next=new WebOsSession(tv);
        WebOsSession old;
        if(sessions.TryGetValue(tv.Id,out old))old.Dispose();
        sessions[tv.Id]=next;
    }
    static object Find(object node,string key){
        var d=node as Dictionary<string,object>; if(d==null)return null;
        if(d.ContainsKey(key))return d[key];
        foreach(var child in d.Values){var found=Find(child,key); if(found!=null)return found;}
        return null;
    }
    static object Run(string tv,string cmd){
        if(!Regex.IsMatch(tv,@"^Device[0-9]+$"))throw new Exception("Invalid TV selection.");
        var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"LGTV Companion\LGTVcli.exe"),cmd+" "+tv){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
        };
        using(var p=Process.Start(start)){
            var output=p.StandardOutput.ReadToEndAsync();
            if(!p.WaitForExit(4500)){try{p.Kill();}catch(InvalidOperationException){} throw new Exception("The TV connection timed out.");}
            var root=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(output.Result);
            if(root==null || !root.ContainsKey(tv) || Find(root[tv],"error")!=null || object.Equals(Find(root[tv],"returnValue"),false))
                throw new Exception("The TV did not respond. Check its IP address, pairing and network connection.");
            return root[tv];
        }
    }
    public static int Get(string id){
        WebOsSession session;
        if(sessions.TryGetValue(id,out session))return session.Get();
        return VolumeFrom(Run(id,"-request audio/getVolume"));
    }
    public static int VolumeFrom(object payload){
        var value=Find(payload,"volume");
        while(value is Dictionary<string,object>) value=Find(value,"volume");
        if(!(value is int) || (int)value<0 || (int)value>100)throw new Exception("Could not read the TV volume.");
        return (int)value;
    }
    public static void Send(string target,int value,bool absolute){
        WebOsSession session;
        if(sessions.TryGetValue(target,out session)){session.Adjust(value,absolute);return;}
        if(!Regex.IsMatch(target,@"^Device[0-9]+$"))throw new ArgumentException("Invalid device.");
        string command;
        if(absolute){
            if(value<0 || value>100)throw new ArgumentOutOfRangeException("value");
            command="-volume "+value+" "+target;
        }else command=RelativeCommands(target,value);
        var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"LGTV Companion\LGTV Companion.exe"),command){
            UseShellExecute=false,CreateNoWindow=true
        };
        using(var process=Process.Start(start)){
            if(!process.WaitForExit(3000) || process.ExitCode!=0)
                throw new IOException("LGTV Companion did not accept the volume command.");
        }
    }
    public static string RelativeCommands(string id, int delta){
        if(!Regex.IsMatch(id,@"^Device[0-9]+$") || delta==0 || Math.Abs((long)delta)>100)
            throw new ArgumentException("Invalid volume step.");
        string command="-request audio/volume"+(delta>0 ? "Up " : "Down ")+id;
        return string.Join(" ",Enumerable.Repeat(command,Math.Abs(delta)));
    }
}
