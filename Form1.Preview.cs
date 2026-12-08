using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EplanCleanner
{
    public partial class Form1
    {
        readonly TreeView folders = new TreeView { Dock=DockStyle.Fill, HideSelection=false, CheckBoxes=true };
        readonly Dictionary<string,TreeNode> directoryNodes = new Dictionary<string,TreeNode>(StringComparer.OrdinalIgnoreCase);
        bool locating, syncingChecks;
        string browseDirectory;
        void LocateFile(ResourceItem file)
        {
            TreeNode parent;
            if(!directoryNodes.TryGetValue(Path.GetDirectoryName(file.Path),out parent))return;
            locating=true;
            try { parent.EnsureVisible(); folders.SelectedNode=parent; }
            finally { locating=false; }
        }
        void CheckFolder(TreeNode node,bool on)
        {
            if(syncingChecks)return;
            string dir=node.Tag as string;
            foreach(var x in scanned.Where(x=>x.Candidate && filters[0].Checked && (dir==null || x.Path.StartsWith(dir.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))))
                if(on)marked.Add(x.Path);else marked.Remove(x.Path);
            Render();
        }
        void SyncChecks()
        {
            if(folders.Nodes.Count==0)return;
            var totals=new Dictionary<TreeNode,int>();var picked=new Dictionary<TreeNode,int>();
            foreach(var x in scanned.Where(x=>x.Candidate && filters[0].Checked)){
                TreeNode n;if(!directoryNodes.TryGetValue(Path.GetDirectoryName(x.Path),out n))continue;
                bool on=marked.Contains(x.Path);
                for(;n!=null;n=n.Parent){int k;totals.TryGetValue(n,out k);totals[n]=k+1;if(on){picked.TryGetValue(n,out k);picked[n]=k+1;}}
            }
            syncingChecks=true;
            try {foreach(var n in directoryNodes.Values.Concat(new[]{folders.Nodes[0]})){int t,p;totals.TryGetValue(n,out t);picked.TryGetValue(n,out p);n.Checked=t>0 && p==t;n.ForeColor=p>0 && p<t?Color.DarkOrange:folders.ForeColor;n.ToolTipText=string.Format("已勾选 {0} / {1} 个待核实文件（含子目录）",p,t);}}
            finally {syncingChecks=false;}
        }
        readonly List<ResourceItem> scanned = new List<ResourceItem>();
        readonly HashSet<string> marked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly CheckBox[] filters = new CheckBox[4];
        readonly ComboBox operation = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Width=90 };
        readonly Label counts = new Label { Dock=DockStyle.Bottom, Height=27 };
        bool rendering;
        sealed class ActionRow : Panel
        {
            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                int x=Padding.Left;
                foreach(Control c in Controls){x+=c.Margin.Left;c.Location=new Point(x,(ClientSize.Height-c.Height)/2);x+=c.Width+c.Margin.Right;}
            }
        }
        void SetupPreview(TabPage page)
        {
            var split=new SplitContainer { Dock=DockStyle.Fill, Width=700, SplitterDistance=205 }; page.Controls.Add(split);split.Panel1.Controls.Add(folders);split.Panel2.Controls.Add(preview);
            foreach(var pair in new[]{Tuple.Create("类型",62),Tuple.Create("动作",100),Tuple.Create("判断依据",215),Tuple.Create("完整路径",600)}) preview.Columns.Add(pair.Item1,pair.Item2);
            page.Controls.Add(counts);var bar=Bar(page,DockStyle.Top);bar.AutoSize=true;
            var names=new[]{"未引用（待核实）","部件库已引用","保护规则","同名保留"};
            for(int i=0;i<4;i++){var check=filters[i]=new CheckBox { Text=names[i],Checked=true,AutoSize=true };bar.Controls.Add(check);check.CheckedChanged+=(s,e)=>RebuildTree();}
            folders.ShowNodeToolTips=true;
            folders.AfterSelect+=(s,e)=>{if(!locating){browseDirectory=e.Node.Tag as string;Render();}};
            folders.NodeMouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left && folders.HitTest(e.Location).Location==TreeViewHitTestLocations.Label && !string.Equals(browseDirectory,e.Node.Tag as string,StringComparison.OrdinalIgnoreCase)){browseDirectory=e.Node.Tag as string;Render();}};
            folders.AfterCheck+=(s,e)=>CheckFolder(e.Node,e.Node.Checked);
            preview.MouseUp+=(s,e)=>{var row=preview.GetItemAt(e.X,e.Y);if(e.Button==MouseButtons.Left && row!=null)LocateFile((ResourceItem)row.Tag);};
            Button(bar,"勾选可见候选",()=>Bulk(true));Button(bar,"取消可见勾选",()=>Bulk(false));
            var actions=new ActionRow { Dock=DockStyle.Bottom, Height=46, Name="previewActions" };page.Controls.Add(actions);
            Button(actions,"只读扫描",async ()=>await Scan(false));actions.Controls.Add(operation);operation.Items.AddRange(new[]{"隔离","删除"});operation.SelectedIndex=0;
            Button(actions,"隔离勾选项",async ()=>await Scan(true));var isolate=actions.Controls[actions.Controls.Count-1];
            Button(actions,"删除所选项",async ()=>await Scan(true,true));var delete=actions.Controls[actions.Controls.Count-1];delete.Enabled=false;
            actions.PerformLayout();
            operation.SelectedIndexChanged+=(s,e)=>{delete.Enabled=operation.SelectedIndex==1;isolate.Enabled=!delete.Enabled;Render();};
            preview.ItemCheck+=(s,e)=>{if(rendering)return;var row=preview.Items[e.Index];var x=(ResourceItem)row.Tag;bool on=x.Candidate && e.NewValue==CheckState.Checked;e.NewValue=on?CheckState.Checked:CheckState.Unchecked;if(on)marked.Add(x.Path);else marked.Remove(x.Path);row.SubItems[1].Text=ActionText(on);CountVisible();SyncChecks();};
            var menu=new ContextMenuStrip();ListViewItem hit=null;
            Action<bool> open=location=>{try{if(hit==null)return;string path=((ResourceItem)hit.Tag).Path;if(!File.Exists(path))throw new IOException("文件已不存在。请重新扫描。");Process.Start(location?new ProcessStartInfo("explorer.exe","/select,\""+path+"\""):new ProcessStartInfo(path){UseShellExecute=true});}catch(Exception ex){Error(ex);}};
            menu.Items.Add("打开文件",null,(s,e)=>open(false));menu.Items.Add("打开所在位置",null,(s,e)=>open(true));preview.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Right && (hit=preview.GetItemAt(e.X,e.Y))!=null)menu.Show(preview,e.Location);};preview.Disposed+=(s,e)=>menu.Dispose();
        }
        string ActionText(bool on){return !on?"保留":operation.SelectedIndex==1?"待删除（回收站）":"待隔离";}
        static int FilterIndex(ResourceItem x){return x.Candidate?0:x.Reason=="部件库已引用"?1:x.Reason=="保护规则"?2:3;}
        void Bulk(bool on){foreach(ListViewItem row in preview.Items){var x=(ResourceItem)row.Tag;if(on && x.Candidate)marked.Add(x.Path);else marked.Remove(x.Path);}Render();}
        int totalPending,visiblePending,visibleMarked;
        void CountVisible(){counts.Text=string.Format("全库待核实 {0} 项  |  当前范围待核实 {1} 项  |  当前已勾选 {2} 项",totalPending,visiblePending,visibleMarked=preview.Items.Cast<ListViewItem>().Count(r=>marked.Contains(((ResourceItem)r.Tag).Path)));}
        void Render(){if(rendering)return;rendering=true;preview.BeginUpdate();try{preview.Items.Clear();visiblePending=0;string dir=browseDirectory;foreach(var x in scanned){if(!filters[FilterIndex(x)].Checked || (dir!=null && !x.Path.StartsWith(dir.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)))continue;bool on=marked.Contains(x.Path);var row=new ListViewItem(new[]{x.Kind,ActionText(on),x.Reason,x.Path}){Tag=x,Checked=on,ForeColor=x.Candidate?Color.DarkSlateBlue:Color.DimGray};preview.Items.Add(row);if(x.Candidate)visiblePending++;}CountVisible();SyncChecks();}finally{preview.EndUpdate();rendering=false;}}
        void Populate(List<ResourceItem> result){scanned.AddRange(result);totalPending=result.Count(x=>x.Candidate);browseDirectory=null;RebuildTree();}
        void RebuildTree()
        {
            var expanded=new HashSet<string>(directoryNodes.Where(p=>p.Value.IsExpanded).Select(p=>p.Key),StringComparer.OrdinalIgnoreCase);
            locating=syncingChecks=true;folders.BeginUpdate();
            try {
                directoryNodes.Clear();folders.Nodes.Clear();TreeNode all=null;
                var groups=scanned.Where(x=>filters[FilterIndex(x)].Checked).GroupBy(x=>x.Kind);
                foreach(var group in groups){
                    if(all==null)all=folders.Nodes.Add("全部资源");
                    int index=group.Key=="宏"?1:group.Key=="文档"?3:2;
                    string root=Path.GetFullPath(roots[index].Text.Trim()).TrimEnd('\\');
                    var category=all.Nodes.Add(group.Key+" · "+Path.GetFileName(root));category.Tag=root;directoryNodes[root]=category;
                    foreach(var x in group){string path=Path.GetDirectoryName(x.Path);var stack=new Stack<string>();while(path!=null && !directoryNodes.ContainsKey(path)){stack.Push(path);path=Path.GetDirectoryName(path);}if(path==null)continue;var parent=directoryNodes[path];while(stack.Count>0){path=stack.Pop();parent=parent.Nodes.Add(Path.GetFileName(path));parent.Tag=path;directoryNodes[path]=parent;}}
                }
                foreach(var path in expanded){TreeNode n;if(directoryNodes.TryGetValue(path,out n))n.Expand();}
                TreeNode selected=null;if(browseDirectory!=null && !directoryNodes.TryGetValue(browseDirectory,out selected))browseDirectory=null;
                if(all!=null){all.Expand();folders.SelectedNode=selected??all;}
            } finally {folders.EndUpdate();locating=syncingChecks=false;}
            Render();
        }
    }
}
