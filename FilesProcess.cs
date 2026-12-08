using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EplanCleanner
{
    internal sealed class ResourceItem
    {
        internal string Path, Kind, Reason;
        internal bool Candidate;
        internal long Length;
        internal DateTime Modified;
    }
    internal static class FilesProcess
    {
        internal static readonly string Store = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EplanDataClean");
        internal static readonly string Rules = Path.Combine(Store, "protected.txt");
        internal static readonly string Vault = Path.Combine(Store, "quarantine");
        private static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;
        private static bool Within(string path, string root) { return IgnoreCase.Equals(path, root) || path.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }
        private static void CheckLinks(string path)
        {
            for (string current = path; current != null; current = Path.GetDirectoryName(current))
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new IOException("不处理链接或联接点：" + current);
        }
        private static IEnumerable<string> Walk(string root)
        {
            foreach (var path in Directory.EnumerateFileSystemEntries(root))
            {
                var attr = File.GetAttributes(path);
                if ((attr & FileAttributes.ReparsePoint) != 0) throw new IOException("扫描范围含链接或联接点：" + path);
                if ((attr & FileAttributes.Directory) == 0) yield return path;
                else foreach (var child in Walk(path)) yield return child;
            }
        }
        internal static List<ResourceItem> Scan(string[] inputs, string[] rules)
        {
            var roots = inputs.Select(x => {
                if (!Path.IsPathRooted(x) || !Directory.Exists(x)) throw new IOException("请选择存在的绝对目录：" + x);
                var p = Path.GetFullPath(x).TrimEnd('\\');
                if (p.Length <= 2 || Within(Store,p) || Within(p,Store)) throw new IOException("目录范围不安全：" + x);
                CheckLinks(p); return p;
            }).ToArray();
            if (roots.Any(x => roots.Count(y => Within(x,y)) != 1)) throw new IOException("四个目录不能相同或互相包含。");
            var refs = roots.Select(x => new HashSet<string>(IgnoreCase)).ToArray();
            var databases = Walk(roots[0]).Where(x => IgnoreCase.Equals(Path.GetExtension(x), ".mdb")).ToArray();
            if (databases.Length == 0) throw new IOException("部件目录中没有 MDB，无法判断引用。");
            foreach (var db in databases) MdbProcess.Read(db, roots, refs);
            var result = new List<ResourceItem>();
            string[][] extensions = { null, new[]{".ema"}, new[]{".png",".jpg",".bmp"}, new[]{".pdf"} };
            for (int i = 1; i < roots.Length; i++) foreach (var path in Walk(roots[i]))
            {
                if (!extensions[i].Contains(Path.GetExtension(path), IgnoreCase)) continue;
                var info = new FileInfo(path);
                var reason = rules.Any(x => Within(path,x)) ? "保护规则" : refs[i].Contains(path) ? "部件库已引用" : refs[i].Contains(info.Name) ? "与库中引用同名，保守保留" : null;
                result.Add(new ResourceItem { Path=path, Kind=new[]{"","宏","图片","文档"}[i], Reason=reason ?? "未找到部件引用，用途未知", Candidate=reason==null, Length=info.Length, Modified=info.LastWriteTimeUtc });
            }
            return result;
        }
        internal static void Validate(ResourceItem item)
        {
            if (!item.Candidate) throw new IOException("该资源受保护。");
            CheckLinks(item.Path);
            var info = new FileInfo(item.Path);
            if (!info.Exists || info.Length != item.Length || info.LastWriteTimeUtc != item.Modified) throw new IOException("预览后文件已变化：" + item.Path);
        }
        internal static void Isolate(ResourceItem item)
        {
            Validate(item);
            string dir = Path.Combine(Vault, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir,"original.txt"),item.Path);
            File.Move(item.Path, Path.Combine(dir,"payload"));
        }
        internal static void Restore(string dir)
        {
            string original = File.ReadAllText(Path.Combine(dir,"original.txt"));
            CheckLinks(Path.GetDirectoryName(original));
            File.Move(Path.Combine(dir,"payload"), original); // 目标存在时抛错，不覆盖。
        }
    }
}
