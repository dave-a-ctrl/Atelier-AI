using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;

class Pty : IDisposable {
 [StructLayout(LayoutKind.Sequential)] struct Size { public short x,y; public Size(int a,int b){x=(short)a;y=(short)b;} }
 [StructLayout(LayoutKind.Sequential)] struct Startup {
 public int cb; public IntPtr reserved,desktop,title; public int x,y,w,h,cols,rows,fill,flags;
 public short show,cb2; public IntPtr res2,input,output,error,list;
 }
 [StructLayout(LayoutKind.Sequential)] struct Info { public IntPtr process,thread; public int pid,tid; }
 const string K="kernel32.dll";
 [DllImport(K,SetLastError=true)] static extern bool CreatePipe(out IntPtr r,out IntPtr w,IntPtr attr,int size);
 [DllImport(K)] static extern int CreatePseudoConsole(Size s,IntPtr r,IntPtr w,int flags,out IntPtr pc);
 [DllImport(K)] static extern int ResizePseudoConsole(IntPtr pc,Size s);
 [DllImport(K)] static extern void ClosePseudoConsole(IntPtr pc);
 [DllImport(K)] static extern bool CloseHandle(IntPtr h);
 [DllImport(K,SetLastError=true)] static extern bool InitializeProcThreadAttributeList(IntPtr l,int n,int flags,ref IntPtr size);
 [DllImport(K,SetLastError=true)] static extern bool UpdateProcThreadAttribute(IntPtr l,int flags,IntPtr key,IntPtr val,IntPtr len,IntPtr prev,IntPtr ret);
 [DllImport(K)] static extern void DeleteProcThreadAttributeList(IntPtr l);
 [DllImport(K,SetLastError=true,CharSet=CharSet.Unicode)] static extern bool CreateProcess(string app,StringBuilder cmd,IntPtr a,IntPtr b,bool inherit,int flags,IntPtr env,string cwd,ref Startup si,out Info pi);
 [DllImport(K)] static extern uint WaitForSingleObject(IntPtr h,uint ms);
 [DllImport(K)] static extern bool ReadFile(SafeFileHandle h,byte[] buf,int count,out int n,IntPtr ov);
 [DllImport(K)] static extern bool WriteFile(SafeFileHandle h,byte[] buf,int count,out int n,IntPtr ov);
 IntPtr pc; SafeFileHandle input,output;
 System.Collections.Concurrent.BlockingCollection<byte[]> queue=new System.Collections.Concurrent.BlockingCollection<byte[]>();
 static void Check(bool ok){if(!ok)throw new Win32Exception();}
 public Pty(string cwd,string args,int cols,int rows,Action<byte[]> data,Action done){
 IntPtr r=IntPtr.Zero,w=IntPtr.Zero,i,o,bytes=IntPtr.Zero; Startup si=new Startup(); Info pi;
 bool init=false;
 try{
 Check(CreatePipe(out r,out i,IntPtr.Zero,0));input=new SafeFileHandle(i,true);
 Check(CreatePipe(out o,out w,IntPtr.Zero,0));output=new SafeFileHandle(o,true);
 Marshal.ThrowExceptionForHR(CreatePseudoConsole(new Size(cols,rows),r,w,0,out pc));
 InitializeProcThreadAttributeList(IntPtr.Zero,1,0,ref bytes);
 si.cb=Marshal.SizeOf(si);si.list=Marshal.AllocHGlobal(bytes);
 Check(InitializeProcThreadAttributeList(si.list,1,0,ref bytes));init=true;
 Check(UpdateProcThreadAttribute(si.list,0,(IntPtr)0x20016,pc,(IntPtr)IntPtr.Size,IntPtr.Zero,IntPtr.Zero));
 var cmd=Path.Combine(Environment.SystemDirectory,"cmd.exe");
 Check(CreateProcess(cmd,new StringBuilder("\""+cmd+"\" /d /v:off "+args),IntPtr.Zero,IntPtr.Zero,false,0x80000,IntPtr.Zero,cwd,ref si,out pi));
 shellId=pi.pid;CloseHandle(pi.thread);
 }catch{Dispose();if(output!=null)output.Dispose();throw;}
 finally{if(init)DeleteProcThreadAttributeList(si.list);if(si.list!=IntPtr.Zero)Marshal.FreeHGlobal(si.list);if(r!=IntPtr.Zero)CloseHandle(r);if(w!=IntPtr.Zero)CloseHandle(w);}
 Run(delegate {int n;byte[] b=new byte[32768];while(ReadFile(output,b,b.Length,out n,IntPtr.Zero)&&n>0){var part=new byte[n];Buffer.BlockCopy(b,0,part,0,n);data(part);}output.Dispose();done();});
 Run(delegate {int n;foreach(var b in queue.GetConsumingEnumerable())if(!WriteFile(input,b,b.Length,out n,IntPtr.Zero))break;input.Dispose();});
 Run(delegate {WaitForSingleObject(pi.process,0xffffffff);CloseHandle(pi.process);Dispose();});
 }
 readonly int shellId;
 public int Shell{get{return shellId;}}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Entry {
 public int size,usage,pid; public IntPtr heap; public int module,threads,parent,priority,flags;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string name;
 }
 [DllImport(K)] static extern IntPtr CreateToolhelp32Snapshot(int flags,int pid);
 [DllImport(K,CharSet=CharSet.Unicode)] static extern bool Process32First(IntPtr h,ref Entry e);
 [DllImport(K,CharSet=CharSet.Unicode)] static extern bool Process32Next(IntPtr h,ref Entry e);
 // The program opened by this command window, or 0.
 // Every program with the one that started it.
 public static System.Collections.Generic.Dictionary<int,int> Parents(){
 var all=new System.Collections.Generic.Dictionary<int,int>();var h=CreateToolhelp32Snapshot(2,0);if(h==new IntPtr(-1))return all;
 try{var e=new Entry{size=Marshal.SizeOf(typeof(Entry))};if(Process32First(h,ref e))do{all[e.pid]=e.parent;}while(Process32Next(h,ref e));}finally{CloseHandle(h);}
 return all;
 }
 public static int Child(int shell,string exe){
 var h=CreateToolhelp32Snapshot(2,0);
 if(h==new IntPtr(-1))return 0;
 try{
 var e=new Entry{size=Marshal.SizeOf(typeof(Entry))};
 if(Process32First(h,ref e))do{
 if(e.parent==shell&&String.Equals(exe,e.name,StringComparison.OrdinalIgnoreCase))return e.pid;
 }while(Process32Next(h,ref e));
 return 0;
 }finally{CloseHandle(h);}
 }
 static void Run(ThreadStart fn){new Thread(fn){IsBackground=true}.Start();}
 public void Send(string s){lock(queue)if(pc!=IntPtr.Zero)queue.Add(Encoding.UTF8.GetBytes(s));}
 public void Resize(int x,int y){lock(queue)if(pc!=IntPtr.Zero)ResizePseudoConsole(pc,new Size(x,y));}
 public void Dispose(){lock(queue){if(pc!=IntPtr.Zero){var h=pc;pc=IntPtr.Zero;Run(delegate{ClosePseudoConsole(h);});}queue.CompleteAdding();}}
}
