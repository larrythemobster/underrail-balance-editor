namespace UnderrailBalance.Editor;
internal sealed partial class EditorForm
{
    private void ShowMerchants(PanelSpec spec)
    {
        var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Margin=new Padding(0)};
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,46));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,52));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,42));outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        outer.Controls.Add(new Label{Text="Merchants",Font=new Font("Segoe UI Semibold",22),Dock=DockStyle.Fill,ForeColor=Ink},0,0);
        outer.Controls.Add(new Label{Text="Choose a store to change its trade and restock rules, or set global defaults. Store settings take priority over global modifiers.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,1);
        var selector=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};
        selector.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));selector.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));
        var search=new TextBox{PlaceholderText="Search merchants...",Dock=DockStyle.Fill};
        var list=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=420};
        selector.Controls.Add(search,0,0);selector.Controls.Add(list,1,0);outer.Controls.Add(selector,0,2);
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=new Padding(0)};
        var rows=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=1,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(0,0,16,0)};
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));scroll.Controls.Add(rows);outer.Controls.Add(scroll,0,3);
        MerchantReference[] shown=[];bool filling=false;
        void Add(Control control,int height){rows.RowStyles.Add(new RowStyle(SizeType.Absolute,Equals(control.Tag,"direct-row")?Math.Max(height,120):height));rows.Controls.Add(control,0,rows.RowCount++);}
        void Note(string text,int height=48)=>Add(new Label{Text=text,ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},height);
        void Render()
        {
            if(filling)return;
            var before=rendering;rendering=true;rows.SuspendLayout();
            try
            {
                foreach(Control c in rows.Controls.Cast<Control>().ToArray()){rows.Controls.Remove(c);c.Dispose();}
                rows.RowStyles.Clear();rows.RowCount=0;
                if(list.SelectedIndex<0)return;
                if(list.SelectedIndex==0)
                {
                    librarySelection[spec.Id]="global";
                    if(MerchantReferences.Stores.Length==0)Note("Start the prepared game once, close it and reload settings to prepare the individual merchant list.",66);
                    Note("Global defaults apply unless a merchant has a custom setting.");
                    foreach(var field in spec.Fields)Add(DirectRow(spec,new DirectField(field,100,"100%","%")),86);
                    return;
                }
                var merchant=shown[list.SelectedIndex-1];librarySelection[spec.Id]=merchant.id;
                Add(new Label{Text=merchant.Name,Font=new Font("Segoe UI Semibold",16),Dock=DockStyle.Fill,ForeColor=Ink},40);
                Note("Store label derived from the installed store definition. Shared store definitions affect all merchants using that store.");
                foreach(var field in merchant.Fields())Add(DirectRow(spec,field),86);
                if(!merchant.restock.HasValue||merchant.restock<=0)Note("This store has no standard positive restock interval. Its original scheduling rules are preserved.");
                else if(merchant.restock>1440)Note("Original restock interval: "+merchant.restock+" min. This unusually long schedule is not individually editable.");
            }
            finally{rows.ResumeLayout();rendering=before;}
        }
        void Fill()
        {
            var prior=librarySelection.GetValueOrDefault(spec.Id,"global");var q=search.Text.Trim();
            shown=MerchantReferences.Stores.Where(r=>r.Name.Contains(q,StringComparison.OrdinalIgnoreCase)||r.id.Contains(q,StringComparison.OrdinalIgnoreCase)).ToArray();
            filling=true;try{list.Items.Clear();list.Items.Add("All merchants (global)");list.Items.AddRange(shown.Select(r=>r.Name).ToArray());int i=Array.FindIndex(shown,r=>r.id==prior);list.SelectedIndex=i>=0?i+1:q.Length>0&&shown.Length>0?1:0;}finally{filling=false;}
            Render();
        }
        search.TextChanged+=(s,e)=>Fill();list.SelectedIndexChanged+=(s,e)=>Render();Fill();page.Controls.Add(outer);page.Enabled=store!=null;
    }
}
