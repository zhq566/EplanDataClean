using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.IO;

namespace EplanCleanner
{
    internal static class MdbProcess
    {
        internal static void Read(string database, string[] roots, HashSet<string>[] references)
        {
            var settings = new OleDbConnectionStringBuilder { Provider = "Microsoft.Jet.OLEDB.4.0", DataSource = database };
            settings["Mode"] = "Read";
            try
            {
                using (var connection = new OleDbConnection(settings.ConnectionString))
                {
                    try { connection.Open(); }
                    catch (OleDbException ex) { throw new IOException("连接失败（请检查驱动、权限或文件占用）：" + ex.Message, ex); }
                    ReadColumn(connection, "tblpart", "graphicmacro", roots[1], "$(MD_MACROS)", references[1]);
                    ReadColumn(connection, "tblpart", "groupsymbolmacro", roots[1], "$(MD_MACROS)", references[1]);
                    ReadColumn(connection, "tblpart", "picturefile", roots[2], "$(MD_IMG)", references[2]);
                    ReadColumn(connection, "tblQuerytext", "qtext", roots[3], "$(MD_DOCUMENTS)", references[3]);
                }
            }
            catch (Exception ex) { throw new IOException("无法完整读取部件库：" + database + "\n" + ex.Message, ex); }
        }

        private static void ReadColumn(OleDbConnection connection, string table, string column, string root, string token, HashSet<string> target)
        {
            using (var cmd = new OleDbCommand("SELECT [" + column + "] FROM [" + table + "]", connection))
            using (var rows = cmd.ExecuteReader())
                while (rows.Read())
                {
                    string raw = Convert.ToString(rows[0]);
                    // 文档记录通常为路径 + 换行 + 多语言标题。逐行检查，不能只取第一行后丢弃其他 PDF。
                    var values = column == "qtext" ? raw.Split(new[]{'\r','\n'}, StringSplitOptions.RemoveEmptyEntries) : new[]{raw};
                    foreach (string entry in values)
                    {
                    string value = entry.Trim().Trim('"').Replace('/', '\\');
                    if (value.Length == 0) continue;
                    // qtext 也包含普通文本；只处理与本工具扫描范围相关的 PDF 引用。
                    if (column == "qtext" && value.IndexOf(".pdf", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (value.StartsWith(token + "\\", StringComparison.OrdinalIgnoreCase)) value = value.Substring(token.Length + 1);
                    if (value.Contains("$(") || value.Contains("%") || value.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || value.IndexOfAny(new[]{';','*','?','|'}) >= 0 || (column == "qtext" && !value.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidDataException("无法确认引用：" + table + "." + column + " → " + value);
                    var path = Path.GetFullPath(Path.Combine(root, value));
                    target.Add(path);
                    // 相对路径、文本前缀或不同机器上的绝对路径可能指向同名资源；保守保留。
                    target.Add(Path.GetFileName(path));
                    }
                }
        }
    }
}
