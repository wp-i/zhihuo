using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Zhihuo {
    // The trusted public key is compiled into both the installed launcher and the app.
    // Never import a key, a command line or an executable path from a delivery package.
    internal static class LocalChannel {
        const int SignatureSize=384,Limit=32*1024*1024;
        static readonly byte[] domain=Encoding.ASCII.GetBytes("ZhiHuo.windows.x64.workshop.v1\0");
        internal const string LaunchFile="ZhiHuoStart.exe";
        internal const string OptOut="manual-updates.flag";
        internal static string Source(string home){
            var pointer=Path.Combine(home,"course-source.txt");
            if(!File.Exists(pointer))return null;
            if(new FileInfo(pointer).Length>4096)throw new InvalidDataException();
            string raw=File.ReadAllText(pointer).Trim();
            if(raw.Length<4||raw.Length>1024||!Char.IsLetter(raw[0])||raw[1]!=':'||raw[2]!='\\'||raw.IndexOf(':',2)>=0)
                throw new InvalidDataException();
            var json=Path.GetFullPath(raw);
            var courses=Path.GetDirectoryName(json);
            if(!String.Equals(Path.GetFileName(json),"javascript-text.json",StringComparison.OrdinalIgnoreCase)||
               !String.Equals(Path.GetFileName(courses),"courses",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            var folder=Path.GetDirectoryName(courses);
            if(new DriveInfo(Path.GetPathRoot(folder)).DriveType!=DriveType.Fixed)throw new InvalidDataException();
            for(string p=folder;p!=null;p=Path.GetDirectoryName(p))
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            var channel=Path.Combine(folder,"ZhiHuo.zhup");
            if(File.Exists(channel)&&(File.GetAttributes(channel)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            return channel;
        }
        static byte[] ReadVerified(string path){
            byte[] signature,app;
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
            using(var reader=new BinaryReader(f)){
                if(f.Length<4096+SignatureSize || f.Length>Limit+SignatureSize)throw new InvalidDataException();
                signature=reader.ReadBytes(SignatureSize);
                app=reader.ReadBytes((int)f.Length-SignatureSize);
                if(app.Length+SignatureSize!=f.Length)throw new InvalidDataException();
            }
            byte[] modulus;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("workshop.publisher"))
            using(var r=new BinaryReader(stream)){modulus=r.ReadBytes(SignatureSize);}
            using(var verifier=RSA.Create())
            using(var sha=SHA256.Create()){
                verifier.ImportParameters(new RSAParameters{Modulus=modulus,Exponent=new byte[]{1,0,1}});
                var signed=domain.Concat(sha.ComputeHash(app)).ToArray();
                if(!verifier.VerifyData(signed,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))
                    throw new InvalidDataException("本机更新签名不匹配");
            }
            return app;
        }
        internal static string Digest(byte[] data){
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        }
        internal static Version VersionOf(string path){
            var info=FileVersionInfo.GetVersionInfo(path);
            if(info.ProductName!="枝火"||info.FileDescription!="枝火 · 前端工坊")throw new InvalidDataException("应用名称不匹配");
            return new Version(info.FileMajorPart,info.FileMinorPart,info.FileBuildPart,info.FilePrivatePart);
        }
        // Stage an authenticated app in the installation directory for a same-volume replace.
        internal static string Check(string home,bool apply,out bool pending){
            pending=false;
            string target=Path.Combine(home,"ZhiHuo.exe"),path=Source(home);
            if(path==null||!File.Exists(path))return "未找到本机更新包，继续使用已安装版本。";
            var bytes=ReadVerified(path);
            string hash=Digest(bytes);
            if(hash==Digest(File.ReadAllBytes(target)))return "已与本机发布版本同步。";
            var blocked=Path.Combine(home,"failed-update.txt");
            if(File.Exists(blocked)&&File.ReadAllText(blocked)==hash)return "新版启动失败，已恢复上次可用版本。";
            string staged=Path.Combine(home,"zhihuo-"+Guid.NewGuid().ToString("N")+".tmp");
            try{
                using(var f=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(bytes,0,bytes.Length);
                if(Digest(File.ReadAllBytes(staged))!=hash)throw new InvalidDataException();
                Version newer=VersionOf(staged),old=VersionOf(target);
                if(newer<old)return "已安装的版本更新，已跳过旧包。";
                if(newer==old)return "同版本文件不同，未覆盖当前程序。";
                pending=true;
                if(!apply)return "已验证新版 "+newer.ToString(3)+"，可在重启后使用。";
                string backup=Path.Combine(home,"ZhiHuo.previous");
                if(File.Exists(backup))File.Delete(backup);
                File.Replace(staged,target,backup);
                return "已更新到 "+newer.ToString(3)+"。";
            }finally{if(File.Exists(staged))File.Delete(staged);}
        }
    }
}
