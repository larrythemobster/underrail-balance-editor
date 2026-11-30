namespace UnderrailBalance.Editor;
internal sealed partial class EditorForm
{
    private void ShowPsi(PanelSpec spec)
    {
        var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Margin=new Padding(0)};
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,46));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,48));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,44));outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        outer.Controls.Add(new Label{Text="Psionics",Font=new Font("Segoe UI Semibold",22),Dock=DockStyle.Fill,ForeColor=Ink},0,0);
        outer.Controls.Add(new Label{Text="Adjust individual psi abilities. Base costs are shown before character bonuses. Changes apply to matching player and enemy abilities.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,1);
        var filters=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0)};
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,32));filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,26));filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));
        var search=new TextBox{PlaceholderText="Search abilities...",Dock=DockStyle.Fill};
        var school=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
        school.Items.AddRange(new[]{"All schools","Thought Control","Psychokinesis","Metathermics","Temporal Manipulation"});school.SelectedIndex=0;
        var select=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,DropDownWidth=420};
        filters.Controls.Add(search,0,0);filters.Controls.Add(school,1,0);filters.Controls.Add(select,2,0);outer.Controls.Add(filters,0,2);
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=new Padding(0)};
        var rows=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=1,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(0,0,16,0)};
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));scroll.Controls.Add(rows);outer.Controls.Add(scroll,0,3);
        PsiReference[] shown=[];
        void Add(Control c,int h){rows.RowStyles.Add(new RowStyle(SizeType.Absolute,Equals(c.Tag,"direct-row")?Math.Max(h,120):h));rows.Controls.Add(c,0,rows.RowCount++);}
        void Note(string text,int height=52)=>Add(new Label{Text=text,ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},height);
        void Render()
        {
            var was=rendering;rendering=true;rows.SuspendLayout();
            try
            {
                foreach(Control c in rows.Controls.Cast<Control>().ToArray()){rows.Controls.Remove(c);c.Dispose();}
                rows.RowStyles.Clear();rows.RowCount=0;
                if(PsiReferences.Abilities.Length==0){Note("Start the prepared game once, close it and reload settings to prepare the psionics list.",80);return;}
                if(select.SelectedIndex<0){Note("No matching abilities.");return;}
                var ability=shown[select.SelectedIndex];librarySelection[spec.Id]=ability.id;
                Add(new Label{Text=ability.name,Font=new Font("Segoe UI Semibold",16),ForeColor=Ink,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},40);
                Note(ability.SchoolName+(ability.aura?" | Sustained ability":" | Active ability"),35);
                foreach(var f in ability.Fields())Add(DirectRow(spec,f),86);
                if(!ability.aura&&!ability.Fields().Any(f=>f.Field.Key.EndsWith(".cooldown")))Note("No separate cooldown. Shared psi cooldowns are unchanged.");
                if(ability.aura)Note("Sustained effects use separate resource rules. Their ongoing costs are not currently editable.");
                if(!ability.Fields().Any())Note("No editable settings for this sustained ability.");
            }finally{rows.ResumeLayout();rendering=was;}
        }
        void Fill()
        {
            var prior=librarySelection.GetValueOrDefault(spec.Id);
            shown=PsiReferences.Abilities.Where(a=>(school.SelectedIndex==0||a.SchoolName==(string)school.SelectedItem)&&a.name.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
            select.Items.Clear();select.Items.AddRange(shown.Select(a=>a.name).ToArray());
            int i=Array.FindIndex(shown,a=>a.id==prior);
            select.SelectedIndex=i>=0?i:shown.Length>0?0:-1;
            if(shown.Length==0)Render();
        }
        search.TextChanged+=(s,e)=>Fill();school.SelectedIndexChanged+=(s,e)=>Fill();select.SelectedIndexChanged+=(s,e)=>Render();Fill();
        page.Controls.Add(outer);page.Enabled=store!=null;
    }
}
