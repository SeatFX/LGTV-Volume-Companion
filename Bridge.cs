using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

class Gesture {
    string last;
    long deadline;
    public void Reset(){last=null; deadline=0;}
    public bool Take(string endpoint,float level,int dir,long now,bool enabled,bool direct=false){
        if(direct){Reset();return true;}
        if(endpoint!=last){Reset(); last=endpoint;}
        bool top=level>=.99999f;
        bool route=(dir>0 && top) || (dir<0 && (level<=.00001f || (enabled && top && now<deadline)));
        // A native upward step can itself reach 100. Confirm the level on the next event.
        deadline=enabled && (dir>0 || (route && top)) ? now+2000 : 0;
        return route;
    }
}
class Bridge : IDisposable {
    delegate IntPtr Keyboard(int code,IntPtr msg,IntPtr data);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int type,Keyboard fn,IntPtr module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr handle);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr handle,int code,IntPtr msg,IntPtr data);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    readonly Keyboard callback;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly VolumePipe pipe=new VolumePipe("LGTVyolo");
    readonly Gesture gesture=new Gesture();
    readonly Settings settings;
    readonly object gate=new object();
    readonly List<int> pending=new List<int>();
    readonly HashSet<int> held=new HashSet<int>();
    readonly Action<string> status;
    IntPtr hook;
    string endpoint,tv;
    int revision, sequence;
    bool running;
    public Bridge(Settings settings,Action<string> status){
        this.settings=settings; this.status=status; callback=Key;
        hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
        if(hook==IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
    }
    public void Reset(){lock(gate){revision++; pending.Clear(); endpoint=null; tv=null;} gesture.Reset();}
    public void Observe(string current){if(endpoint!=null && current!=endpoint)Reset();}
    IntPtr Key(int code,IntPtr msg,IntPtr data){
        if(code>=0){
            int k=Marshal.ReadInt32(data);
            if(k==0xAE || k==0xAF){
                int m=msg.ToInt32();
                if((m==0x101 || m==0x105) && held.Remove(k)) return (IntPtr)1;
                if(m==0x100 || m==0x104){
                    try{
                        float level; string id=Audio.Current(out level), target;
                        Observe(id);
                        if(settings.Links.TryGetValue(id,out target)){
                            if(endpoint!=id || tv!=target){Reset(); lock(gate){endpoint=id; tv=target;}}
                            int dir=k==0xAF ? 1 : -1;
                            if(gesture.Take(id,level,dir,clock.ElapsedMilliseconds,settings.Window,settings.DirectOutputs.Contains(id))){
                                lock(gate){
                                    sequence++;
                                    pending.Add(dir*settings.Step(target));
                                    if(!running){running=true; ThreadPool.QueueUserWorkItem(delegate{Drain();});}
                                }
                                held.Add(k); return (IntPtr)1;
                            }
                        }
                    } catch(Exception){Reset();}
                    held.Remove(k);
                }
            }
        }
        return CallNextHookEx(hook,code,msg,data);
    }
    void Drain(){
        while(true){
            string id,target; int version;
            lock(gate){
                if(pending.Count==0){running=false;return;}
                id=endpoint; target=tv; version=revision;
            }
            try{
                float unused;
                if(Audio.Current(out unused)!=id){lock(gate){if(revision==version) pending.Clear();}continue;}
                int delta;
                lock(gate){
                    if(revision!=version)continue;
                    delta=pending[0];pending.RemoveAt(0);
                }
                pipe.Adjust(target,delta);
                lock(gate){
                    if(revision==version && pending.Count==0){
                        status("Volume command sent. Waiting for the TV…");
                        ScheduleReadback(target,version);
                    }
                }
            } catch(Exception ex){
                lock(gate){if(revision==version)pending.Clear();}
                status("Could not send volume command. Check the LGTV Companion service. "+ex.GetBaseException().Message);
            }
        }
    }
    System.Threading.Timer readback;
    void ScheduleReadback(string target,int version){
        if(readback!=null)readback.Dispose();
        int expected=sequence;
        readback=new System.Threading.Timer(delegate{
            lock(gate){if(revision!=version || sequence!=expected)return;}
            string message;
            try{message="Volume reported by TV: "+Companion.Get(target)+" / 100";}
            catch(Exception){message="Volume command sent. The TV did not report its volume.";}
            lock(gate){if(revision==version && sequence==expected)status(message);}
        },null,550,Timeout.Infinite);
    }
    public void Dispose(){UnhookWindowsHookEx(hook); Reset(); pipe.Dispose(); lock(gate){if(readback!=null)readback.Dispose();}}
}
