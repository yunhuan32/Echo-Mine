using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.IO;
using System.IO.Compression;
using System.Threading;

[Serializable] public sealed class PvpWirePacket {
    public string kind,playerName,note;
    public int slot,playerCount,matchSize,characterId;
    public int[] characterIds,weaponIds;
    public int weaponId,round;
    public float countdown;
    public bool started;
    public string[] names;
    public bool[] connected;
    public PvpInput input;
    public PvpSnapshot snapshot;
}

/// <summary>Small LAN-only UDP transport. Unity/game state is only touched on the main thread.</summary>
public sealed class PvpNet : IDisposable {
    public sealed class Datagram {public string json;public IPEndPoint endpoint;}
    readonly ConcurrentQueue<Datagram> received=new ConcurrentQueue<Datagram>();
    UdpClient socket;
    IPEndPoint host;
    Thread receiver;
    volatile bool running;
    public bool IsHost{get;private set;}

    public void StartHost(int port){
        Stop();socket=new UdpClient(AddressFamily.InterNetwork);socket.Client.ExclusiveAddressUse=false;socket.Client.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.ReuseAddress,true);socket.Client.Bind(new IPEndPoint(IPAddress.Any,port));IsHost=true;StartReceiver();
    }
    public void StartClient(string address,int port){
        Stop();IPAddress ip;
        if(!IPAddress.TryParse(address,out ip)){foreach(IPAddress a in Dns.GetHostAddresses(address))if(a.AddressFamily==AddressFamily.InterNetwork){ip=a;goto found;}throw new Exception("无法解析主机地址");}
        found: if(ip.AddressFamily!=AddressFamily.InterNetwork)throw new Exception("请输入IPv4地址");
        socket=new UdpClient(AddressFamily.InterNetwork);host=new IPEndPoint(ip,port);IsHost=false;StartReceiver();
    }
    void StartReceiver(){running=true;receiver=new Thread(ReceiveLoop){IsBackground=true,Name="EchoMine LAN receiver"};receiver.Start();}
    void ReceiveLoop(){
        while(running){try{IPEndPoint ep=new IPEndPoint(IPAddress.Any,0);byte[] bytes=socket.Receive(ref ep);if(!IsHost&&!ep.Equals(host))continue;
            if(IsHost&&bytes.Length>4096)continue;
            received.Enqueue(new Datagram{json=IsHost?Encoding.UTF8.GetString(bytes):Decode(bytes),endpoint=ep});}catch(ObjectDisposedException){break;}catch(SocketException){if(!running)break;}catch{if(!running)break;}}
    }
    public bool TryReceive(out Datagram packet)=>received.TryDequeue(out packet);
    // One compressed state per simulation frame, reused for all endpoints.
    public static byte[] Pack(string json){
        byte[] raw=Encoding.UTF8.GetBytes(json);
        using(var buf=new MemoryStream()){
            buf.WriteByte(1);
            using(var z=new DeflateStream(buf,CompressionLevel.Fastest,true))z.Write(raw,0,raw.Length);
            return buf.ToArray();
        }
    }
    public static string Decode(byte[] bytes){
        if(bytes[0]!=1)return Encoding.UTF8.GetString(bytes);
        using(var z=new DeflateStream(new MemoryStream(bytes,1,bytes.Length-1),CompressionMode.Decompress))
        using(var result=new MemoryStream()){
            byte[] buf=new byte[8192];int n;
            while((n=z.Read(buf,0,buf.Length))>0){
                if(result.Length+n>2000000)throw new InvalidDataException();
                result.Write(buf,0,n);
            }
            return Encoding.UTF8.GetString(result.GetBuffer(),0,(int)result.Length);
        }
    }
    public void SendHost(byte[] data,IPEndPoint endpoint){
        if(socket==null||endpoint==null)return;
        try{socket.Send(data,data.Length,endpoint);}catch(SocketException){}
    }
    public void SendHost(string json,IPEndPoint endpoint){if(socket==null||endpoint==null)return;byte[] data=Encoding.UTF8.GetBytes(json);try{socket.Send(data,data.Length,endpoint);}catch{}}
    public void SendServer(string json){if(socket==null||host==null)return;byte[] data=Encoding.UTF8.GetBytes(json);try{socket.Send(data,data.Length,host);}catch{}}
    public void Dispose()=>Stop();
    public void Stop(){
        running=false;try{socket?.Close();}catch{}socket=null;try{if(receiver!=null&&receiver.IsAlive)receiver.Join(180);}catch{}receiver=null;host=null;while(received.TryDequeue(out _)){}
    }
}
