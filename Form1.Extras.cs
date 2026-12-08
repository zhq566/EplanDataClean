using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EplanCleanner
{
    public partial class Form1
    {
        private ComboBox profiles;
        private List<string[]> detected = new List<string[]>();
        private void SetupDiscovery(Control page)
        {
            var panel=Bar(page,DockStyle.Top);
            profiles=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Width=320,AccessibleName="识别出的部件目录" };
            panel.Controls.Add(profiles);
            profiles.SelectedIndexChanged+=(s,e)=>{int index=profiles.SelectedIndex;if(index<0 || index>=detected.Count)return;for(int i=0;i<roots.Length;i++) roots[i].Text=detected[index][i];status.Text="已填入识别结果，请核对后扫描。";};
            Button(panel,"选择 Data 根目录…",async ()=>{using(var d=new FolderBrowserDialog { Description="选择包含部件、宏、图片和文档的 Data 根目录" }) if(d.ShowDialog(this)==DialogResult.OK) await Detect(new[]{d.SelectedPath});});
            panel.AutoSize=true;
            Shown+=async (s,e)=>{if(tabs.Enabled) await Detect(Discovery.Defaults());};
        }
        private async Task Detect(IEnumerable<string> locations)
        {
            if(busy)return; busy=true; tabs.Enabled=false; status.Text="正在识别主数据目录…";
            try {
                detected=await Task.Run(()=>Discovery.Find(locations)); profiles.Items.Clear();profiles.Items.AddRange(detected.Select(x=>x[0]).ToArray());
                if(detected.Count==1) profiles.SelectedIndex=0;
                else status.Text=detected.Count==0?"没有识别到完整的主数据目录，请选择 Data 根目录或逐项浏览。":"找到多组主数据，请在下拉列表中选择，不会自动覆盖当前路径。";
            } catch(Exception ex){status.Text="未能识别目录，请选择 Data 根目录或逐项浏览："+ex.Message;} finally{tabs.Enabled=true;busy=false;}
        }
        private void BuildAbout()
        {
            var page=Page("关于"); page.AutoScroll=true;
            var layout=new TableLayoutPanel { Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,RowCount=1,Padding=new Padding(10) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,240));page.Controls.Add(layout);
            var legal=new Label { AutoSize=true,Dock=DockStyle.Fill,Padding=new Padding(8),Text="EPLAN 主数据清理助手  ·  "+Application.ProductVersion+"\n\n用途与边界\n核对部件库与宏、图片、PDF 的关联。未找到部件引用，不代表插件没有使用该文件。\n\n法律说明\n本工具为非官方独立项目，与 EPLAN 及其关联公司无隶属、合作或认可关系。EPLAN 名称及商标归各自权利人所有，仅用于说明数据来源和适用范围。\n\n本工具不授予第三方软件或数据的使用权。请自行取得必要授权。软件按现状提供，不保证识别所有引用；隔离前请备份并关闭使用这些资源的程序。" };
            layout.Controls.Add(legal,0,0);
            var support=new FlowLayoutPanel {AutoSize=true,Dock=DockStyle.Top,FlowDirection=FlowDirection.TopDown,WrapContents=false};layout.Controls.Add(support,1,0);
            var picture=new PictureBox {SizeMode=PictureBoxSizeMode.Zoom,Size=new Size(222,255),AccessibleName="作者赞赏码"};
            using(var stream=typeof(Form1).Assembly.GetManifestResourceStream("EplanCleanner.coffee.jpg")) using(var image=Image.FromStream(stream)) picture.Image=new Bitmap(image);
            picture.Disposed+=(s,e)=>picture.Image.Dispose();support.Controls.Add(picture);support.Controls.Add(new Label {AutoSize=true,MaximumSize=new Size(220,0),Text="支持作者 · 赞赏完全自愿，不解锁功能，也不构成购买或技术支持承诺。"});
        }
    }
}
