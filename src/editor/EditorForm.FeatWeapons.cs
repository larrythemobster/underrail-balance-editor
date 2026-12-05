using UnderrailBalance.Plugin;
namespace UnderrailBalance.Editor;
internal sealed partial class EditorForm
{
    private Control FeatWeaponsRow(PanelSpec spec,string feat)
    {
        var rules=FeatEffects.Rules.Where(r=>r.Feat==feat&&FeatEffects.WeaponToggle(r)).ToArray();
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,ColumnCount=1,RowCount=3,Padding=new Padding(12,8,12,8),Margin=new Padding(0,0,0,6)};
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,33));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,29));
        panel.Controls.Add(new Label{Text=feat=="b03"?"Select weapon types that receive the critical damage bonus.":feat=="q1"?"Select weapon types that receive the Bullet Time AP reduction.":"Select weapon types that receive the AP and initiative bonuses.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);
        var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=rules.Length>6?4:3,RowCount=2,Margin=new Padding(0)};
        for(int i=0;i<grid.ColumnCount;i++)grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/grid.ColumnCount));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent,50));grid.RowStyles.Add(new RowStyle(SizeType.Percent,50));
        var toggles=new List<(FeatEffects.Rule Rule,CheckBox Box)>();
        foreach(var r in rules)
        {
            var key=("",r.Key);bool selected=values[spec].TryGetValue(key,out var raw)?raw=="1":r.Original==1;
            var box=new CheckBox{Tag=r.Key,Text=r.Label+(r.Original==1?" (original)":""),Checked=selected,AutoSize=true,Dock=DockStyle.Fill,ForeColor=Ink};
            tips.SetToolTip(box,r.Detail);
            box.CheckedChanged+=(s,e)=>{
                if(box.Checked==(r.Original==1))values[spec].Remove(key);
                else values[spec][key]=box.Checked?"1":"0";
                MarkDirty();
            };
            toggles.Add((r,box));
            int i=toggles.Count-1;grid.Controls.Add(box,i%grid.ColumnCount,i/grid.ColumnCount);
        }
        panel.Controls.Add(grid,0,1);
        var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.Controls.Add(new Label{Text=feat=="b03"?"Additional weapon types require full focus.":feat=="dtc"?"Firearm and energy pistol eligibility are independent.":"Pistols retain the original firearm-only check.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);
        var reset=new Button{Text="Reset weapon types",AutoSize=true,Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,Margin=new Padding(0)};
        reset.Click+=(s,e)=>{foreach(var pair in toggles){pair.Box.Checked=pair.Rule.Original==1;values[spec].Remove(("",pair.Rule.Key));}MarkDirty();};
        footer.Controls.Add(reset,1,0);panel.Controls.Add(footer,0,2);return panel;
    }
}
