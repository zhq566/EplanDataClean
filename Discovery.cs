using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EplanCleanner
{
    internal static class Discovery
    {
        internal static IEnumerable<string> Defaults()
        {
            foreach (var drive in new[]{@"C:\", @"D:\"})
                foreach (var path in new[]{@"Users\Public\EPLAN\Data", @"Users\Public\Documents\EPLAN\Data", @"EPLAN\Data", @"ProgramData\EPLAN\Data", @"Program Files\EPLAN\Data", @"Program Files (x86)\EPLAN\Data"})
                    yield return Path.Combine(drive, path);
            var env = Environment.GetEnvironmentVariable("EPLAN_DATA");
            if (!string.IsNullOrWhiteSpace(env)) yield return env;
            var common = Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments);
            if (!string.IsNullOrEmpty(common)) {
                yield return Path.Combine(common, "EPLAN", "Data");
                var parent = Directory.GetParent(common);
                if (parent != null) yield return Path.Combine(parent.FullName, "EPLAN", "Data");
            }
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "EPLAN", "Data");
        }
        internal static List<string[]> Find(IEnumerable<string> locations)
        {
            var results = new List<string[]>();
            foreach (var location in locations.Distinct(StringComparer.OrdinalIgnoreCase))
            foreach (var layout in new[]{new[]{"部件","宏","图片","文档"}, new[]{"Parts","Macros","Images","Documents"}})
            {
                if (!Directory.Exists(location)) continue;
                var categories = layout.Select(x=>Path.Combine(location,x)).ToArray();
                if (!categories.All(Directory.Exists)) continue;
                var companies = Directory.GetDirectories(categories[0]);
                foreach (var company in companies) {
                    string name=Path.GetFileName(company);
                    var roots=categories.Select(x=>Path.Combine(x,name)).ToArray();
                    if (roots.All(Directory.Exists) && HasMdb(roots[0])) results.Add(roots);
                }
                if (Directory.EnumerateFiles(categories[0],"*.mdb").Any()) results.Add(categories);
            }
            return results.GroupBy(x=>Path.GetFullPath(x[0]),StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToList();
        }
        static bool HasMdb(string path)
        {
            if ((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) return false;
            return Directory.EnumerateFiles(path,"*.mdb").Any() || Directory.EnumerateDirectories(path).Any(HasMdb);
        }
    }
}
