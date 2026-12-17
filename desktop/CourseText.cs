using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Zhihuo {
    internal sealed class CourseTextSettings {
        public string selected, cachedFrom, cachedJson;
    }

    // A course text file can change only plain text drawn in learning screens.
    // Functions, starters, tests, examples and the dependency graph come from the application.
    internal sealed class CourseTextStore {
        const int MaxBytes=131072;
        const string Format="zhihuo.javascript.text-v1";
        readonly string settingsFile, applicationFolder;
        readonly UTF8Encoding utf8=new UTF8Encoding(false,true);
        CourseTextSettings settings=new CourseTextSettings();
        internal Course Current {get;private set;}
        internal string Source {get;private set;}
        internal string Status {get;private set;}

        internal CourseTextStore(string dataFolder,string appFolder) {
            settingsFile=Path.Combine(dataFolder,"course-text-settings.json");
            applicationFolder=appFolder;
            try {settings=Json.Read<CourseTextSettings>(ReadFile(settingsFile,MaxBytes*3))??settings;}
            catch(Exception e){if(!FileOrDataError(e))throw;}
            Refresh();
        }
        static Course BuiltIn(){return Json.Read<Course>(Program.Text("course.course.json"));}
        static bool FileOrDataError(Exception e){
            return e is IOException || e is InvalidDataException || e is UnauthorizedAccessException ||
                e is System.Security.SecurityException || e is ArgumentException || e is InvalidOperationException || e is NotSupportedException;
        }
        string ReadFile(string path,int limit){
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                if(file.Length>limit)throw new InvalidDataException();
                var bytes=new byte[(int)file.Length];int read=0;
                while(read<bytes.Length){
                    int n=file.Read(bytes,read,bytes.Length-read);
                    if(n==0)throw new EndOfStreamException();read+=n;
                }
                if(file.ReadByte()!=-1)throw new InvalidDataException();
                return utf8.GetString(bytes).TrimStart('\uFEFF');
            }
        }
        static string LocalPath(string path,string extension=".json"){
            if(String.IsNullOrWhiteSpace(path)||path.Length>1024||!Regex.IsMatch(path,@"^[A-Za-z]:[\\/]")||
               !String.Equals(Path.GetExtension(path),extension,StringComparison.OrdinalIgnoreCase)||path.IndexOf(':',2)>=0)
                throw new InvalidDataException();
            string full=Path.GetFullPath(path);
            var drive=new DriveInfo(Path.GetPathRoot(full));
            if(drive.DriveType!=DriveType.Fixed && drive.DriveType!=DriveType.Removable)throw new InvalidDataException();
            // A user-selected local file must stay local even if a directory is replaced by a link.
            for(string part=full;part!=null;part=Path.GetDirectoryName(part))
                if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            return full;
        }
        string DeliverySource(){
            string pointer=Path.Combine(applicationFolder,"course-source.txt");
            if(File.Exists(pointer)) {
                using(var input=new FileStream(pointer,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                    if(input.Length>4096)throw new InvalidDataException();
                    using(var reader=new StreamReader(input,utf8,true))return reader.ReadToEnd().Trim();
                }
            }
            string adjacent=Path.Combine(applicationFolder,"courses","javascript-text.json");
            return File.Exists(adjacent)?adjacent:null;
        }
        internal string NewerInstaller(out Version version){
            if(Program.Managed){version=null;return null;}
            version=null;
            try{
                string source=DeliverySource();
                if(String.IsNullOrEmpty(source)||!String.Equals(Path.GetFileName(source),"javascript-text.json",StringComparison.OrdinalIgnoreCase))return null;
                string courses=Path.GetDirectoryName(source);
                if(String.IsNullOrEmpty(courses)||!String.Equals(Path.GetFileName(courses),"courses",StringComparison.OrdinalIgnoreCase))return null;
                string root=Path.GetDirectoryName(courses);
                if(String.IsNullOrEmpty(root))return null;
                string path=LocalPath(Path.Combine(root,"ZhiHuo-Setup.exe"),".exe");
                var info=FileVersionInfo.GetVersionInfo(path);
                if((info.ProductName!="枝火"&&info.ProductName!="枝火 · 前端工坊")||info.FileDescription!="枝火桌面安装程序")return null;
                var next=new Version(info.FileMajorPart,info.FileMinorPart,info.FileBuildPart,info.FilePrivatePart);
                if(next<=Program.Self.GetName().Version)return null;
                version=next;return path;
            }catch(Exception e){if(!FileOrDataError(e)&&!(e is System.ComponentModel.Win32Exception))throw;return null;}
        }
        static IDictionary<string,object> Fields(object value,params string[] required){
            var map=value as IDictionary<string,object>;
            if(map==null||map.Count!=required.Length||!required.All(map.ContainsKey))throw new InvalidDataException();
            return map;
        }
        static string Plain(object value,int limit){
            var s=value as string;
            if(String.IsNullOrWhiteSpace(s)||s.Length>limit||s.Any(Char.IsControl))throw new InvalidDataException();
            return s;
        }
        static Course Parse(string json){
            var course=BuiltIn();
            var serializer=new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=12};
            var root=Fields(serializer.DeserializeObject(json),"format","revision","lessons");
            if(!Object.Equals(root["format"],Format)||!(root["revision"] is int)||(int)root["revision"]<1)
                throw new InvalidDataException();
            course.textRevision=(int)root["revision"];
            var entries=Fields(root["lessons"],course.lessons.Select(l=>l.id).ToArray());
            foreach(var lesson in course.lessons){
                var row=Fields(entries[lesson.id],"name","minutes","brief","idea","hints");
                lesson.name=Plain(row["name"],45);lesson.brief=Plain(row["brief"],800);lesson.idea=Plain(row["idea"],800);
                string minutes=Plain(row["minutes"],9);
                if(!Regex.IsMatch(minutes,@"\A[1-9][0-9]{0,2}(?:[–-][1-9][0-9]{0,2})?\z"))throw new InvalidDataException();
                var bounds=minutes.Split('–','-');
                if(bounds.Length==2 && Int32.Parse(bounds[0],CultureInfo.InvariantCulture)>Int32.Parse(bounds[1],CultureInfo.InvariantCulture))
                    throw new InvalidDataException();
                lesson.minutes=minutes;
                var hints=row["hints"] as object[];
                if(hints==null||hints.Length<1||hints.Length>6)throw new InvalidDataException();
                lesson.hints=hints.Select(h=>Plain(h,700)).ToArray();
            }
            return course;
        }
        void Save(CourseTextSettings next){
            string temporary=settingsFile+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(temporary,Json.Write(next),utf8);
                if(File.Exists(settingsFile))File.Replace(temporary,settingsFile,null);else File.Move(temporary,settingsFile);
            }finally{if(File.Exists(temporary))File.Delete(temporary);}
            settings=next;
        }
        internal void Refresh(){
            Current=BuiltIn();Source=null;Status="使用随程序提供的课程。";
            try{
                Source=settings.selected??DeliverySource()??settings.cachedFrom;
                if(String.IsNullOrEmpty(Source))return;
                bool sameSource=String.Equals(Source,settings.cachedFrom,StringComparison.OrdinalIgnoreCase);
                int cachedRevision=0;
                if(sameSource&&!String.IsNullOrEmpty(settings.cachedJson)){
                    try{var cached=Parse(settings.cachedJson);cachedRevision=cached.textRevision;if(cachedRevision>=Current.textRevision)Current=cached;}
                    catch(Exception e){if(!FileOrDataError(e))throw;}
                }
                var text=ReadFile(LocalPath(Source),MaxBytes);
                var candidate=Parse(text);
                if(candidate.textRevision<Current.textRevision){Status="文件中的课程版本较早，已保留当前版本。";return;}
                if(cachedRevision==candidate.textRevision&&text!=settings.cachedJson&&Json.Write(candidate)!=Json.Write(Current)){
                    Status="同一版本出现了不同内容，已保留上一次的课程。";return;
                }
                Current=candidate;
                if(!sameSource||text!=settings.cachedJson){
                    try{Save(new CourseTextSettings{selected=settings.selected,cachedFrom=Source,cachedJson=text});}
                    catch(Exception e){if(!FileOrDataError(e))throw;Status="本次已载入课程，缓存未能保存。";return;}
                }
                Status="已读取课程文件，下次打开时会再检查。";
            }catch(Exception e){
                if(!FileOrDataError(e))throw;
                Status="未能读取有效的课程文件，继续使用课程第 "+Current.textRevision+" 版。";
            }
        }
        internal bool Select(string path){
            try{
                string full=LocalPath(path);
                if(String.Equals(full,Source,StringComparison.OrdinalIgnoreCase)){Refresh();return true;}
                string text=ReadFile(full,MaxBytes);var candidate=Parse(text);
                if(candidate.textRevision<BuiltIn().textRevision){Status="这个文件早于内置课程，原有设置已保留。";return false;}
                Save(new CourseTextSettings{selected=full,cachedFrom=full,cachedJson=text});
                Source=full;Current=candidate;Status="已连接课程文件，下次打开时会再检查。";return true;
            }catch(Exception e){if(!FileOrDataError(e))throw;Status="课程文件无效或无法保存设置，原有课程已保留。";return false;}
        }
        internal void UseBuiltIn(){
            try{Save(new CourseTextSettings{selected=""});Refresh();}
            catch(Exception e){if(!FileOrDataError(e))throw;Status="未能保存设置，原有课程已保留。";}
        }
    }
}
