using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading.Tasks;

// The service consumes a NUL-terminated UTF-16LE command line per read on a byte pipe.
sealed class VolumePipe : IDisposable {
    readonly string name;
    readonly object gate = new object();
    NamedPipeClientStream connection;
    bool closed;

    public VolumePipe(string name){ this.name = name; }

    NamedPipeClientStream Connect(){
        lock(gate){
            if(closed) throw new ObjectDisposedException("VolumePipe");
            if(connection != null && connection.IsConnected) return connection;
            var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            try { client.Connect(750); }
            catch { client.Dispose(); throw; }
            connection = client;
            // Events are broadcasts. A volume query uses LGTVcli for its targeted JSON reply.
            ConsumeEvents(client);
            return client;
        }
    }
    async void ConsumeEvents(NamedPipeClientStream client){
        var buffer = new byte[4096];
        try { while(await client.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false) > 0) {} }
        catch(IOException) {}
        catch(InvalidOperationException) {}
        catch(OperationCanceledException) {}
        finally { Drop(client); }
    }
    void Drop(NamedPipeClientStream client){
        lock(gate){
            if(connection == client) connection = null;
        }
        client.Dispose();
    }
    // Called by the single volume worker. Never replay a possibly delivered relative step.
    public void Adjust(string id,int delta){
        if(delta==0 || Math.Abs((long)delta)>100) throw new ArgumentOutOfRangeException("delta");
        var client = Connect();
        try {
            while(delta!=0){
                int batch=Math.Sign(delta)*Math.Min(Math.Abs(delta),8);
                byte[] frame=Encoding.Unicode.GetBytes(Companion.RelativeCommands(id,batch)+"\0");
                client.Write(frame,0,frame.Length);
                client.WaitForPipeDrain();
                delta-=batch;
            }
        } catch { Drop(client); throw; }
    }
    public void Dispose(){
        NamedPipeClientStream client;
        lock(gate){closed=true;client=connection;connection=null;}
        if(client!=null)client.Dispose();
    }
}
