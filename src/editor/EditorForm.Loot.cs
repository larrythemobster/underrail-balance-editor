using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal sealed partial class EditorForm
{
    private bool showGlobalLoot;

    private void ShowLoot(PanelSpec spec)
    {
        var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Margin=new Padding(0)};
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,58));
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,38));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        outer.Controls.Add(new Label{Text="Loot",Font=new Font("Segoe UI Semibold",22),ForeColor=Ink,Dock=DockStyle.Fill},0,0);
        outer.Controls.Add(new Label{Text="Change stack sizes when a new container rolls one of these items. Existing containers, enemy drops and drop chances do not change.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,1);
        var selector=new TableLayoutPanel{ColumnCount=3,RowCount=1,Dock=DockStyle.Fill,Margin=new Padding(0)};
        selector.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,98));
        selector.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));
        selector.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));
        var search=new TextBox{Dock=DockStyle.Fill,PlaceholderText="Item name",AccessibleName="Search loot"};
        var list=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Loot items"};
        selector.Controls.Add(new Label{Text="Search loot",ForeColor=Muted,Dock=DockStyle.Fill,Padding=new Padding(3,4,0,0)},0,0);
        selector.Controls.Add(search,1,0);selector.Controls.Add(list,2,0);outer.Controls.Add(selector,0,2);

        var scroll=new Panel{AutoScroll=true,Dock=DockStyle.Fill,Margin=new Padding(0)};
        var rows=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Margin=new Padding(0),Padding=new Padding(0,0,16,0)};
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        scroll.Controls.Add(rows);outer.Controls.Add(scroll,0,3);page.Controls.Add(outer);page.Enabled=store!=null;
        var items=LootSettings.Items.OrderBy(i=>i.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
        LootSettings.ItemRule[] visible=[];
        bool filling=false;
        void Add(TableLayoutPanel target,Control control,int height)
        {
            target.RowStyles.Add(new RowStyle(SizeType.Absolute,Equals(control.Tag,"direct-row")?Math.Max(height,120):height));
            target.Controls.Add(control,0,target.RowCount++);
        }
        void Render()
        {
            foreach(Control child in rows.Controls.Cast<Control>().ToArray())child.Dispose();
            rows.RowStyles.Clear();rows.RowCount=0;
            if(list.SelectedIndex>=0)
            {
                var item=visible[list.SelectedIndex];librarySelection[spec.Id]=item.Id;
                Add(rows,new Label{Text=item.Name,Font=new Font("Segoe UI Semibold",14),Dock=DockStyle.Fill},34);
                var minimum=new Field(item.MinimumKey,"Minimum stack",1,LootSettings.Limit,"Raise smaller stacks, up to the game's stack limit.");
                var maximum=new Field(item.MaximumKey,"Maximum stack",1,LootSettings.Limit,"Reduce larger stacks. Set both limits equal for a fixed size.");
                Add(rows,DirectRow(spec,new DirectField(minimum,1,"Varies by container","items",ShowOriginalValue:false)),86);
                Add(rows,DirectRow(spec,new DirectField(maximum,LootSettings.Limit,"Varies by container","items",ShowOriginalValue:false)),86);
            }
            else Add(rows,new Label{Text="No matching loot. Try another name.",ForeColor=Muted,Dock=DockStyle.Fill},38);
            var advanced=new CheckBox{Text="Show global loot modifiers",Checked=showGlobalLoot,Dock=DockStyle.Fill};
            Add(rows,advanced,38);
            var global=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,ColumnCount=1,Visible=showGlobalLoot,Margin=new Padding(0)};
            global.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(var field in spec.Fields)Add(global,SettingCard(spec,"",field),116);
            rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));rows.Controls.Add(global,0,rows.RowCount++);
            advanced.CheckedChanged+=(s,e)=>global.Visible=showGlobalLoot=advanced.Checked;
        }
        void Fill()
        {
            string query=search.Text.Trim();
            visible=items.Where(i=>i.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase)).ToArray();
            int selected=Array.FindIndex(visible,i=>i.Id==librarySelection.GetValueOrDefault(spec.Id));
            filling=true;
            try
            {
                list.Items.Clear();list.Items.AddRange(visible.Select(i=>i.Name).ToArray());
                list.SelectedIndex=selected>=0?selected:visible.Length>0?0:-1;
            }
            finally{filling=false;}
            Render();
        }
        list.SelectedIndexChanged+=(s,e)=>{if(!filling)Render();};
        search.TextChanged+=(s,e)=>Fill();
        Fill();
    }
}
