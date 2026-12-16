using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal sealed partial class EditorForm
{
    private ZoneArea[] zoneAreas;
    private static readonly string[] ZoneLabels=ZoneSettings.Levels.Select(s=>s.Replace("PartiallyControlled","Partially controlled")).ToArray();

    private void TestZoneControls(string prefix)
    {
        var search=Children(page).OfType<TextBox>().Single();
        var list=Children(page).OfType<DataGridView>().Single();
        var choice=Children(page).OfType<ComboBox>().Single(c=>c.AccessibleName=="Zone override");
        var filter=Children(page).OfType<CheckBox>().Single();
        var spec=Catalog.Panels.Single(p=>p.Id=="zones");
        var before=TestCollect()[spec.FileName];
        search.Text="United Stations Embassy";
        if(list.Rows.Count!=3||!list.Rows.Cast<DataGridViewRow>().Select(i=>((ZoneArea)i.Tag).Control).Order().SequenceEqual(new[]{0,0,2}))
            throw new InvalidDataException("Unexpected embassy map list.");
        search.Text="jye1";
        if(list.Rows.Count!=1||!choice.Enabled)throw new InvalidDataException("Map ID search failed.");
        int original=choice.SelectedIndex;
        choice.SelectedIndex=2;
        filter.Checked=true;
        if(list.Rows.Count!=1||ProfileCodec.Decode(spec,TestCollect()[spec.FileName])[("","zone.jye1")]!="1")throw new InvalidDataException("Zone edit failed.");
        Children(page).OfType<Button>().Single(b=>b.Text=="Reset area").PerformClick();
        if(list.Rows.Count!=0)throw new InvalidDataException("Reset area still marked modified.");
        filter.Checked=false;
        choice.SelectedIndex=original;
        if(!ProfileStore.Equal(before,TestCollect()[spec.FileName]))throw new InvalidDataException("Zone reset changed the original profile.");
        search.Text="United Stations Embassy";
        dirty=false;UpdateTitle();UpdateSummary();status.Text="Loaded balance profiles. Game must be closed before applying changes.";
        File.WriteAllLines(prefix+"-counts.txt",
            zoneAreas.GroupBy(a=>a.Control).Select(g=>ZoneLabels[g.Key]+": "+g.Count()));
    }

    private void ShowZones(PanelSpec spec)
    {
        var overrides=values[spec];
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Margin=Padding.Empty};
        foreach(int height in new[]{44,38,0,30,44,86})layout.RowStyles.Add(height==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,height));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        page.Controls.Add(layout);
        var title=new Label{Dock=DockStyle.Fill,Font=new Font("Segoe UI Semibold",17),Text=spec.Title,TextAlign=ContentAlignment.MiddleLeft};
        layout.Controls.Add(title,0,0);
        try{zoneAreas??=ZoneReferences.Load(store.Root);}
        catch(Exception error) when(error is IOException or InvalidDataException or UnauthorizedAccessException or System.Runtime.Serialization.SerializationException)
        {
            var message=new Label{Dock=DockStyle.Fill,Text="Cannot read the world map. Check the prepared copy and reload settings. "+error.Message};
            layout.Controls.Add(message,0,2);return;
        }
        var filters=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));filters.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var search=new TextBox{Dock=DockStyle.Fill,AccessibleName="Search areas",PlaceholderText="Search by location or map ID"};
        var region=new ComboBox{Dock=DockStyle.Fill,AccessibleName="Region",DropDownStyle=ComboBoxStyle.DropDownList};
        region.Items.Add("All locations");
        region.Items.AddRange(zoneAreas.Select(a=>a.Region).Distinct().ToArray());region.SelectedIndex=0;
        var modified=new CheckBox{AutoSize=true,Text="Modified only",Margin=new Padding(12,5,3,0)};
        filters.Controls.Add(search,0,0);filters.Controls.Add(region,1,0);filters.Controls.Add(modified,2,0);layout.Controls.Add(filters,0,1);
        var list=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,MultiSelect=false,AccessibleName="Areas",
            SelectionMode=DataGridViewSelectionMode.FullRowSelect,RowHeadersVisible=false,AllowUserToAddRows=false,
            AllowUserToDeleteRows=false,AllowUserToResizeRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor=Color.White,BorderStyle=BorderStyle.None,GridColor=Color.FromArgb(222,229,233),
            CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,EnableHeadersVisualStyles=false,
            ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing,ColumnHeadersHeight=30};
        list.RowTemplate.Height=30;
        list.DefaultCellStyle=new DataGridViewCellStyle{ForeColor=Ink,BackColor=Color.White,SelectionBackColor=Accent,SelectionForeColor=Color.White,Padding=new Padding(4,0,0,0)};
        list.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Navy,ForeColor=Color.White,SelectionBackColor=Navy,Padding=new Padding(4,0,0,0)};
        foreach(var (label,weight) in new[]{("Area",48),("Map ID",16),("Vanilla",18),("Effective",18)})
            list.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=label,FillWeight=weight,SortMode=DataGridViewColumnSortMode.NotSortable});
        list.Columns[2].MinimumWidth=TextRenderer.MeasureText("Partially controlled",Font).Width+14;
        list.Columns[3].MinimumWidth=TextRenderer.MeasureText("Partially controlled *",Font).Width+14;
        layout.Controls.Add(list,0,2);
        var summaryLine=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Muted,AutoEllipsis=true};
        layout.Controls.Add(summaryLine,0,3);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};
        actions.Controls.Add(new Label{AutoSize=true,Text="Override",Margin=new Padding(3,9,8,0)});
        var choice=new ComboBox{AccessibleName="Zone override",DropDownStyle=ComboBoxStyle.DropDownList,Width=190,Margin=new Padding(0,6,14,0)};
        choice.Items.Add("Use vanilla");choice.Items.AddRange(ZoneLabels);actions.Controls.Add(choice);
        AddButton(actions,"Reset area",()=>choice.SelectedIndex=0,false);
        var reset=actions.Controls[actions.Controls.Count-1];
        AddButton(actions,"Reset all zones",ResetTab,false);
        var clear=actions.Controls[actions.Controls.Count-1];
        layout.Controls.Add(actions,0,4);
        layout.Controls.Add(new Label{Dock=DockStyle.Fill,ForeColor=Muted,Text=
            "Uncontrolled: Zone rules don't automatically blame the owner of a trap. Witnesses can still react.\n"+
            "Partially controlled: Triggering a trap can implicate its owner.\n"+
            "Controlled: Discovering a trap or explosive can also implicate its owner.\n"+
            "Cameras, patrols and quest events still apply. Save changes and restart the game."},0,5);

        (string,string) Key(ZoneArea area)=>("","zone."+area.Id.ToLowerInvariant());
        var missing=overrides.Keys.Select(k=>k.Key[5..]).Except(zoneAreas.Select(a=>a.Id),StringComparer.OrdinalIgnoreCase)
            .Select(id=>new ZoneArea(id,"Map not installed","",-1)).ToArray();
        int Level(ZoneArea area)=>overrides.TryGetValue(Key(area),out var value)?value[0]-'0':-1;
        ZoneArea Selected()=>list.CurrentRow?.Tag as ZoneArea;
        bool filtering=false;
        bool synchronizing=false;
        void SelectArea()
        {
            var area=Selected();
            int level=area==null?-1:Level(area);
            synchronizing=true;
            choice.Enabled=area!=null&&area.Control>=0;choice.SelectedIndex=level+1;
            synchronizing=false;
            reset.Enabled=level>=0;clear.Enabled=overrides.Count>0;
            summaryLine.Text=list.Rows.Count==0?"No matching areas. Clear the search or change the filters.":
                $"{list.Rows.Count} shown   |   {overrides.Count} modified   |   "+(area==null?"Select an area":area.Name+"   /   "+area.Id);
        }
        void Fill()
        {
            var previous=Selected();var text=search.Text.Trim();
            filtering=true;
            list.SuspendLayout();
            try
            {
                list.Rows.Clear();int selected=0;
                foreach(var area in zoneAreas.Concat(missing))
                {
                    int level=Level(area);
                    if(area.Control<0&&level<0)continue;
                    if(modified.Checked&&level<0||region.SelectedIndex>0&&area.Region!=region.Text)continue;
                    if(!area.Name.Contains(text,StringComparison.OrdinalIgnoreCase)&&!area.Id.Contains(text,StringComparison.OrdinalIgnoreCase))continue;
                    int index=list.Rows.Add(area.Name,area.Id,area.Control<0?"Unknown":ZoneLabels[area.Control],level<0?ZoneLabels[area.Control]:ZoneLabels[level]+" *");
                    list.Rows[index].Tag=area;
                    if(level>=0)list.Rows[index].Cells[3].Style.ForeColor=Accent;
                    if(area==previous)selected=index;
                }
                if(list.Rows.Count>0)list.CurrentCell=list.Rows[selected].Cells[0];
            }
            finally{list.ResumeLayout();filtering=false;}
            SelectArea();
        }
        void Set(int level)
        {
            var area=Selected();if(area==null||Level(area)==level)return;
            if(level<0)overrides.Remove(Key(area));else overrides[Key(area)]=level.ToString(System.Globalization.CultureInfo.InvariantCulture);
            MarkDirty();Fill();
        }
        list.CurrentCellChanged+=(_,_)=>{if(!filtering)SelectArea();};
        choice.SelectedIndexChanged+=(_,_)=>{if(!synchronizing)Set(choice.SelectedIndex-1);};
        search.TextChanged+=(_,_)=>Fill();region.SelectedIndexChanged+=(_,_)=>Fill();modified.CheckedChanged+=(_,_)=>Fill();
        Fill();
    }
}
