using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EplanCleanner
{
    public partial class Form1 : Form
    {
        readonly TabControl tabs = new TabControl { Dock=DockStyle.Fill };
        readonly TextBox[] roots = new TextBox[4];
        readonly ListView preview = new ListView { Dock=DockStyle.Fill, View=View.Details, FullRowSelect=true, CheckBoxes=true };
        readonly ListBox rules = new ListBox { Dock=DockStyle.Fill, HorizontalScrollbar=true }, vault = new ListBox { Dock=DockStyle.Fill, HorizontalScrollbar=true };
        readonly Label status = new Label { Dock=DockStyle.Bottom, Height=32, TextAlign=ContentAlignment.MiddleLeft, Text="请选择实际使用的四个目录，然后扫描。" };
        bool busy;
        public Form1()
        {
            InitializeComponent(); Controls.Add(tabs); Controls.Add(status);
            Controls.Add(new Label { Text="  EPLAN  /  主数据清理助手", Dock=DockStyle.Top, Height=56, Font=new Font(Font.FontFamily,16), BackColor=Color.FromArgb(31,65,92), ForeColor=Color.White, TextAlign=ContentAlignment.MiddleLeft });
            var main=Page("清理预览"); SetupPreview(main);
            string[] names={"部件","宏","图片","文档"};
            for(int i=3;i>=0;i--) { var row=new Panel { Dock=DockStyle.Top, Height=36 }; main.Controls.Add(row); var box=roots[i]=new TextBox { Dock=DockStyle.Fill }; row.Controls.Add(box); row.Controls.Add(new Label{Text=names[i]+"目录",Dock=DockStyle.Left,Width=82}); var pick=new Button{Text="浏览…",Dock=DockStyle.Right,Width=78}; row.Controls.Add(pick); pick.Click+=(s,e)=>{using(var d=new FolderBrowserDialog()) if(d.ShowDialog(this)==DialogResult.OK) box.Text=d.SelectedPath;}; box.TextChanged+=(s,e)=>InvalidatePreview(); }
            var protection=Page("保护规则"); protection.Controls.Add(rules); PageHint(protection,"保护规则：指定文件或目录（含子目录）后，即使部件库中查不到引用，也会保留。适合插件图片等共享资源。移除规则不会删除文件；请重新扫描。"); var controls=Bar(protection,DockStyle.Bottom);
            Button(controls,"保护目录",()=>{using(var d=new FolderBrowserDialog()) if(d.ShowDialog(this)==DialogResult.OK) SaveRule(d.SelectedPath,false);});
            Button(controls,"保护文件",()=>{using(var d=new OpenFileDialog()) if(d.ShowDialog(this)==DialogResult.OK) SaveRule(d.FileName,false);});
            Button(controls,"移除选中规则",()=>{if(rules.SelectedItem!=null) SaveRule((string)rules.SelectedItem,true);});
            var recovery=Page("隔离恢复"); recovery.Controls.Add(vault); PageHint(recovery,"隔离恢复：隔离会把文件移出原目录并保留副本。选中记录后可恢复到原位置，不覆盖同名文件。移入 Windows 回收站的文件请从回收站恢复。"); var recoveryBar=Bar(recovery,DockStyle.Bottom); Button(recoveryBar,"刷新",LoadVault); Button(recoveryBar,"恢复选中文件",()=>{var item=vault.SelectedItem as VaultEntry; if(item!=null){FilesProcess.Restore(item.Dir); LoadVault(); InvalidatePreview(); status.Text="已恢复："+item.Original;}});
            protection.Controls.SetChildIndex(protection.Controls.OfType<Label>().Single(),protection.Controls.Count-1);
            recovery.Controls.SetChildIndex(recovery.Controls.OfType<Label>().Single(),recovery.Controls.Count-1);
            BuildAbout();
            Shown+=(s,e)=>{try{Directory.CreateDirectory(FilesProcess.Store); if(!File.Exists(FilesProcess.Rules)) using(var f=new FileStream(FilesProcess.Rules,FileMode.CreateNew)){} ReloadRules(); LoadVault();} catch(Exception ex){tabs.Enabled=false; Error(ex);}};
            SetupDiscovery(main);
            FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
        }
        void PageHint(Control page,string text){page.Controls.Add(new Label { Dock=DockStyle.Bottom,Height=60,Padding=new Padding(8),Text=text,BackColor=Color.AliceBlue });}
        TabPage Page(string title){var p=new TabPage(title){Padding=new Padding(12),BackColor=Color.White}; tabs.TabPages.Add(p); return p;}
        FlowLayoutPanel Bar(Control p,DockStyle dock){var b=new FlowLayoutPanel{Dock=dock,Height=48};p.Controls.Add(b);return b;}
        void Button(Control p,string text,Action action){var b=new Button{Text=text,AutoSize=true,Height=34};p.Controls.Add(b);b.Click+=(s,e)=>{try{action();}catch(Exception ex){Error(ex);}};}
        void Error(Exception ex){status.Text="操作未完成";MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        void InvalidatePreview(){scanned.Clear();marked.Clear();directoryNodes.Clear();browseDirectory=null;folders.Nodes.Clear();preview.Items.Clear();totalPending=visiblePending=0;CountVisible();status.Text="请重新扫描以更新预览。";}
        string[] ReadRules(){var lines=File.ReadAllLines(FilesProcess.Rules);return lines.Select(x=>{if(!Path.IsPathRooted(x))throw new IOException("保护规则无效："+x);return Path.GetFullPath(x);}).ToArray();}
        void ReloadRules(){var data=ReadRules();rules.Items.Clear();rules.Items.AddRange(data);}
        void SaveRule(string path,bool remove){InvalidatePreview();var set=new HashSet<string>(ReadRules(),StringComparer.OrdinalIgnoreCase);if(remove)set.Remove(path);else set.Add(path);string tmp=FilesProcess.Rules+Guid.NewGuid().ToString("N");File.WriteAllLines(tmp,set);File.Replace(tmp,FilesProcess.Rules,null);ReloadRules();}
        sealed class VaultEntry{internal string Dir,Original;public override string ToString(){return Original;}}
        void LoadVault(){vault.Items.Clear();if(!Directory.Exists(FilesProcess.Vault))return;foreach(var d in Directory.GetDirectories(FilesProcess.Vault))if(File.Exists(Path.Combine(d,"payload")))vault.Items.Add(new VaultEntry{Dir=d,Original=File.ReadAllText(Path.Combine(d,"original.txt"))});}
        async Task Scan(bool move,bool delete=false)
        {
            if(busy)return;
            var selected=preview.CheckedItems.Cast<ListViewItem>().Select(x=>(ResourceItem)x.Tag).ToArray();
            string action=delete?"移入 Windows 回收站":"移入程序隔离区";
            if(move && selected.Length==0){status.Text="当前范围没有勾选的候选文件。";return;}
            if(move && MessageBox.Show(this,"将当前可见且已勾选的 "+selected.Length+" 个文件"+action+"？插件仍可能使用它们。请确认已备份并关闭 EPLAN 和插件。","确认操作",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            busy=true;tabs.Enabled=false;InvalidatePreview();status.Text="正在核对所有部件库和资源目录…";
            try{var inputs=roots.Select(x=>x.Text.Trim()).ToArray();var protections=ReadRules();var result=await Task.Run(()=>FilesProcess.Scan(inputs,protections));
                if(move){var index=result.ToDictionary(x=>x.Path,StringComparer.OrdinalIgnoreCase);int done=0,skip=0,fail=0;var errors=new List<string>(); foreach(var old in selected){ResourceItem fresh;if(!index.TryGetValue(old.Path,out fresh)||!fresh.Candidate||fresh.Length!=old.Length||fresh.Modified!=old.Modified){skip++;continue;}try{if(delete)RecycleBin.Send(fresh);else FilesProcess.Isolate(fresh);done++;index.Remove(old.Path);}catch(Exception ex){fail++;errors.Add(old.Path+"："+ex.Message);}}LoadVault();Populate(index.Values.ToList());status.Text=string.Format("{0} {1} 项，跳过 {2} 项，失败 {3} 项。",action,done,skip,fail);if(fail>0)MessageBox.Show(this,string.Join("\n",errors.Take(10)),"操作失败");}
                else{Populate(result);status.Text="扫描完成。仅勾选已人工核实的文件。";}
            }catch(Exception ex){InvalidatePreview();Error(ex);}finally{busy=false;tabs.Enabled=true;}
        }
    }
}
