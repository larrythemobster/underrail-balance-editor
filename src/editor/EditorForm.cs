using System.Diagnostics;
using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal sealed partial class EditorForm : Form
{
    private static readonly Color Ink=Color.FromArgb(29,39,49), Muted=Color.FromArgb(80,96,111), Accent=Color.FromArgb(30,103,108), Paper=Color.FromArgb(242,245,247), Navy=Color.FromArgb(28,39,50);
    private readonly Panel page=new(){Dock=DockStyle.Fill,BackColor=Paper};
    private readonly Label target=new(){AutoSize=false,Dock=DockStyle.Fill,Text="Prepare a separate game copy or choose an existing prepared folder.",TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,ForeColor=Muted};
    private readonly Label status=new(){AutoSize=false,Dock=DockStyle.Fill,Text="No changes have been made.",TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,ForeColor=Muted};
    private readonly Dictionary<PanelSpec,Dictionary<(string Section,string Key),string>> values=Catalog.Panels.ToDictionary(p=>p,p=>new Dictionary<(string,string),string>());
    private readonly Dictionary<PanelSpec,Button> nav=new();
    private readonly Dictionary<PanelSpec,string> selections=new();
    private readonly List<Button> targetButtons=new();
    private readonly ToolTip tips=new();
    private readonly Label summary=new(){Dock=DockStyle.Fill,ForeColor=Color.FromArgb(200,216,221),TextAlign=ContentAlignment.MiddleLeft};
    private ProfileStore store;
    private Dictionary<string,byte[]> loaded;
    private PanelSpec current=Catalog.Panels.Single(p=>p.Id=="progression");
    private bool loading,dirty,rendering;
    private bool advanced,armorView;
    private Button armorNav;
    private readonly Dictionary<string,string> librarySelection=new();
    private readonly HashSet<string> forceEmpty=new();
    internal EditorForm()
    {
        Text="Underrail Balance Editor";
        Size=new Size(1210,850);MinimumSize=new Size(960,650);
        StartPosition=FormStartPosition.CenterScreen;Font=new Font("Segoe UI",10);AutoScaleDimensions=new SizeF(96F,96F);AutoScaleMode=AutoScaleMode.Dpi;
        BackColor=Paper;ForeColor=Ink;
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0),Padding=new Padding(0)};
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,228));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var side=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Navy,Padding=new Padding(16,18,16,16),ColumnCount=1,RowCount=14,Margin=new Padding(0)};
        side.RowStyles.Add(new RowStyle(SizeType.Absolute,68));
        var brand=new Label{Text="UNDERRAIL\nBalance Editor",Font=new Font("Segoe UI Semibold",17),ForeColor=Color.White,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
        side.Controls.Add(brand,0,0);
        var pages=new[]{"progression","firearms","armor","items","crafting","economy","loot","feats","psi","gameplay","zones"};
        for(int i=0;i<pages.Length;i++)
        {
            bool armor=pages[i]=="armor";
            var spec=Catalog.Panels.Single(p=>p.Id==(armor?"items":pages[i]));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
            var b=new Button{Text=armor?"Armor":spec.Id switch{"firearms"=>"Weapons","loot"=>"Loot",_=>spec.Title},FlatStyle=FlatStyle.Flat,Dock=DockStyle.Fill,ForeColor=Color.White,BackColor=Navy,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(12,0,0,0),Margin=new Padding(0,3,0,3),Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(46,62,76);
            b.Click+=(s,e)=>{armorView=armor;ShowPage(spec.Sectioned&&current.Sectioned?current:spec);};if(armor)armorNav=b;else nav.Add(spec,b);side.Controls.Add(b,0,i+1);
        }
        var melee=Catalog.Panels.Single(p=>p.Id=="melee");
        nav.Add(melee,nav[Catalog.Panels.Single(p=>p.Id=="firearms")]);
        foreach(var weapon in Catalog.Panels.Where(p=>p.Sectioned))selections[weapon]=weapon.Selectors[0];
        side.RowStyles.Add(new RowStyle(SizeType.Percent,100));side.RowStyles.Add(new RowStyle(SizeType.Absolute,48));side.RowStyles.Add(new RowStyle(SizeType.Absolute,30));
        side.Controls.Add(summary,0,12);
        side.Controls.Add(new Label{Text="Balance editor | 0.44 preview",ForeColor=Color.FromArgb(165,183,193),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,13);
        var main=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(22,14,22,12),Margin=new Padding(0)};
        main.RowStyles.Add(new RowStyle(SizeType.Absolute,82));main.RowStyles.Add(new RowStyle(SizeType.Absolute,36));main.RowStyles.Add(new RowStyle(SizeType.Percent,100));main.RowStyles.Add(new RowStyle(SizeType.Absolute,76));
        var toolbar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoScroll=true,Margin=new Padding(0)};
        AddButton(toolbar,"Prepare game copy",PrepareGame,false);
        AddButton(toolbar,"Open prepared copy",OpenTarget,false);
        AddButton(toolbar,"Import preset",ImportPreset,true);
        AddButton(toolbar,"Export preset",ExportPreset,true);
        AddButton(toolbar,"Restore backup",Restore,true);
        AddButton(toolbar,"Reload settings",Reload,true);
        AddButton(toolbar,"Reset this page",ResetTab,true);
        var bottom=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0)};
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute,28));bottom.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=false,FlowDirection=FlowDirection.RightToLeft,Margin=new Padding(0),Padding=new Padding(0,2,0,0)};
        AddButton(actions,"Play with changes",()=>Launch(true),true,true);
        AddButton(actions,"Save changes",Apply,true);
        AddButton(actions,"Play unmodded",()=>Launch(false),true);
        bottom.Controls.Add(status,0,0);bottom.Controls.Add(actions,0,1);
        tips.SetToolTip(target,"The selected working copy is separate from the original installation.");
        tips.SetToolTip(status,"Changes must be saved and the game restarted before they take effect.");
        main.Controls.Add(toolbar,0,0);main.Controls.Add(target,0,1);main.Controls.Add(page,0,2);main.Controls.Add(bottom,0,3);
        root.Controls.Add(side,0,0);root.Controls.Add(main,1,0);Controls.Add(root);
        FormClosing+=(s,e)=>{if(dirty&&!Discard())e.Cancel=true;};
        ShowPage(current);SetEnabled(false);
    }
    private void AddButton(FlowLayoutPanel parent,string label,Action action,bool requiresTarget,bool primary=false)
    {
        var b=new Button{Text=label,AccessibleName=label,AutoSize=true,Height=34,Margin=new Padding(0,3,7,3),Padding=new Padding(7,0,7,0),FlatStyle=FlatStyle.Flat,
            BackColor=primary?Accent:Color.White,ForeColor=primary?Color.White:Ink,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderColor=primary?Accent:Color.FromArgb(210,219,225);
        b.Click+=(s,e)=>Run(action);parent.Controls.Add(b);
        if(requiresTarget)targetButtons.Add(b);
    }
    private void MarkDirty()
    {
        if(loading||rendering||store==null)return;
        dirty=true;status.Text="Unsaved changes â€” select Save changes before playing.";UpdateTitle();UpdateSummary();
    }
    private void UpdateSummary()=>summary.Text=store==null?"No game selected":values.Values.Sum(v=>v.Count)+" customized settings\n"+(dirty?"Unsaved changes":"Settings saved");
    private void ShowPage(PanelSpec spec)
    {
        current=spec;if(spec.Id!="items")armorView=false;rendering=true;page.SuspendLayout();
        try
        {
            foreach(var b in nav)b.Value.BackColor=(b.Key==spec&&!armorView)||(spec.Sectioned&&b.Key.Sectioned)?Accent:Navy;
            armorNav.BackColor=armorView?Accent:Navy;
            foreach(Control child in page.Controls.Cast<Control>().ToArray()){page.Controls.Remove(child);child.Dispose();}
            if(spec.Id=="progression"){ShowProgression(spec);return;}
            if(spec.Id=="gameplay"){ShowGameplay(spec);return;}
            if(spec.Id=="zones"){ShowZones(spec);return;}
            if(spec.Id=="psi"){ShowPsi(spec);return;}
            if(spec.Id=="economy"){ShowMerchants(spec);return;}
            if(spec.Id=="items"){ShowItems(spec);return;}
            if(spec.Id=="loot"){ShowLoot(spec);return;}
            if(spec.Id=="crafting"||spec.Id=="feats"){ShowLibrary(spec);return;}
            var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=spec.Sectioned?4:3,Margin=new Padding(0)};
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute,46));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,64));
            if(spec.Sectioned)outer.RowStyles.Add(new RowStyle(SizeType.Absolute,158));
            outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            outer.Controls.Add(new Label{Text=nav[spec].Text,Font=new Font("Segoe UI Semibold",22),Dock=DockStyle.Fill,ForeColor=Ink},0,0);
            outer.Controls.Add(new Label{Text=(spec.Sectioned?"Change entire weapon groups or choose a specific weapon. Rules affect both player and enemy weapons.":Friendly.Intro(spec))+"  Turn on a custom value only for settings you want to change.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,1);
            var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=new Padding(0),BackColor=Paper};
            var cards=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Padding=new Padding(0,0,9,0),Margin=new Padding(0)};
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            scroll.Controls.Add(cards);
            void RenderCards()
            {
                bool before=rendering;rendering=true;cards.SuspendLayout();
                try
                {
                    foreach(Control child in cards.Controls.Cast<Control>().ToArray()){cards.Controls.Remove(child);child.Dispose();}
                    cards.RowStyles.Clear();cards.RowCount=0;
                    string section=spec.Sectioned?selections[spec]:"";
                    if(WeaponReferences.Find(section) is WeaponReference original)
                    {
                        var block=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,ColumnCount=1,RowCount=2,Padding=new Padding(13,8,13,8),Margin=new Padding(0,0,0,9)};
                        block.RowStyles.Add(new RowStyle(SizeType.Absolute,30));block.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                        block.Controls.Add(new Label{Text="Original weapon statistics",Font=new Font("Segoe UI Semibold",12),ForeColor=Ink,Dock=DockStyle.Fill},0,0);
                        block.Controls.Add(ReferenceText(original.OriginalSummary()),0,1);
                        cards.RowStyles.Add(new RowStyle(SizeType.Absolute,224));cards.Controls.Add(block,0,cards.RowCount++);
                    }
                    foreach(var f in spec.Fields.Where(f=>(!spec.Sectioned || advanced || Basic(f)) && Applicable(spec,section,f)).OrderBy(f=>spec.Id=="firearms" && f.Key is ("optimalRangeTiles" or "maximumRangeTiles")?0:1))
                    {
                        cards.RowStyles.Add(new RowStyle(SizeType.Absolute,144));
                        cards.Controls.Add(SettingCard(spec,section,f),0,cards.RowCount++);
                    }
                    scroll.AutoScrollPosition=Point.Empty;
                }
                finally{cards.ResumeLayout();rendering=before;}
            }
            if(spec.Sectioned)
            {
                var chooser=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Margin=new Padding(0,0,0,8)};
                chooser.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,220));chooser.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                chooser.RowStyles.Add(new RowStyle(SizeType.Absolute,30));chooser.RowStyles.Add(new RowStyle(SizeType.Absolute,30));chooser.RowStyles.Add(new RowStyle(SizeType.Absolute,28));chooser.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                var scope=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,Margin=new Padding(0,0,12,0)};
                scope.Items.AddRange(new object[]{"Weapon groups","Individual weapons"});
                var weapon=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,Margin=new Padding(0),DropDownWidth=520};
                var search=new TextBox{Dock=DockStyle.Fill,PlaceholderText="Search by weapon name, caliber or type...",Margin=new Padding(0,2,0,2)};
                var showAdvanced=new CheckBox{Text="Show advanced settings",Checked=advanced,Dock=DockStyle.Fill,Margin=new Padding(0)};
                var help=new Label{Dock=DockStyle.Fill,ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft};
                (PanelSpec Panel,string Section)[] shown=[];
                string Label((PanelSpec Panel,string Section) entry)
                {
                    var name=Friendly.Name(entry.Section);
                    var reference=WeaponReferences.Find(entry.Section);

                    if(entry.Section.StartsWith("subtype:")||entry.Section.StartsWith("model:"))name+=entry.Panel.Id=="melee"&&entry.Section.StartsWith("subtype:")?" (weapon type)":" (existing broad rule)";
                    return name;
                }
                void ClearCards()
                {
                    foreach(Control child in cards.Controls.Cast<Control>().ToArray()){cards.Controls.Remove(child);child.Dispose();}
                    cards.RowStyles.Clear();cards.RowCount=0;
                }
                void Fill()
                {
                    bool groups=scope.SelectedIndex==0;
                    search.Enabled=!groups;
                    var all=Catalog.Panels.Where(p=>p.Sectioned).SelectMany(p=>p.Selectors.Select(x=>(Panel:p,Section:x)));
                    shown=all.Where(x=>groups?x.Section.StartsWith("category:") && (x.Section!="category:fusion" || values[x.Panel].Keys.Any(k=>k.Section==x.Section)):
                        x.Section.StartsWith("weapon:")||x.Section.StartsWith("variant:")||x.Section.StartsWith("crafted:")||
                        ((x.Section.StartsWith("subtype:")||x.Section.StartsWith("model:"))&&(x.Panel.Id=="melee"&&x.Section.StartsWith("subtype:")||values[x.Panel].Keys.Any(k=>k.Section==x.Section))))
                        .Where(x=>groups||(Label(x)+" "+(WeaponReferences.Find(x.Section) is WeaponReference w?Friendly.Name("subtype:"+w.subtype):"")).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).OrderBy(Label,StringComparer.OrdinalIgnoreCase).ToArray();
                    weapon.Items.Clear();weapon.Items.AddRange(shown.Select(Label).ToArray());
                    int pos=Array.FindIndex(shown,x=>x.Panel==spec&&x.Section==selections[spec]);
                    weapon.SelectedIndex=pos>=0?pos:shown.Length>0?0:-1;
                    if(shown.Length==0){help.Text="No matching weapons. Try another search.";ClearCards();}
                }
                void Selection()
                {
                    if(weapon.SelectedIndex<0)return;
                    var selected=shown[weapon.SelectedIndex];spec=selected.Panel;current=spec;selections[spec]=selected.Section;
                    help.Text=selected.Section.StartsWith("category:")?"Changes apply to every weapon in this group unless an individual override is set.":
                        (selected.Section.StartsWith("variant:")||selected.Section.StartsWith("crafted:"))?"Q40 is an example. Model rules also match generated shop/loot weapons. Entered damage is the Q40 baseline; quality still scales it. Standard firearm variants retain native attachment effects on customized stats.":
                        selected.Section.StartsWith("weapon:")?(WeaponReferences.Find(selected.Section) is WeaponReference w?Friendly.Name("subtype:"+w.subtype)+" | ":"")+"Changes apply only to this weapon. Original stats are shown below.":
                        selected.Panel.Id=="melee"&&selected.Section.StartsWith("subtype:")?"Applies to all weapons of this type, including crafted weapons, unless an individual override is set. Damage percentage preserves native quality scaling.":"Previously customized broad rule. Clear its overrides to return to group defaults.";
                    RenderCards();
                }
                scope.SelectedIndex=selections[spec].StartsWith("category:")?0:1;
                Fill();scope.SelectedIndexChanged+=(s,e)=>Fill();weapon.SelectedIndexChanged+=(s,e)=>Selection();
                search.TextChanged+=(s,e)=>Fill();showAdvanced.CheckedChanged+=(s,e)=>{advanced=showAdvanced.Checked;if(weapon.SelectedIndex>=0)RenderCards();};
                chooser.Controls.Add(scope,0,0);chooser.Controls.Add(weapon,1,0);chooser.Controls.Add(search,0,1);chooser.SetColumnSpan(search,2);
                chooser.Controls.Add(showAdvanced,0,2);chooser.SetColumnSpan(showAdvanced,2);
                chooser.Controls.Add(help,0,3);chooser.SetColumnSpan(help,2);
                outer.Controls.Add(chooser,0,2);Selection();
            }            else RenderCards();
            outer.Controls.Add(scroll,0,outer.RowCount-1);page.Controls.Add(outer);page.Enabled=store!=null;
        }
        finally{page.ResumeLayout();rendering=false;UpdateSummary();}
    }
    private bool showProgressionLimits=true;

    private void ShowProgression(PanelSpec spec)
    {
        var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(0)};
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,60));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        outer.Controls.Add(new Label{Text=spec.Title,Font=new Font("Segoe UI Semibold",22),Dock=DockStyle.Fill},0,0);
        outer.Controls.Add(new Label{Text="Progression awards apply at creation or level-up; attribute effects apply when stats recalculate after restarting. Use a backup save.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,1);
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=new Padding(0)};
        var rows=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Margin=new Padding(0),Padding=new Padding(0,0,16,0)};
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        void Add(TableLayoutPanel target,Control control,int height)
        {
            target.RowStyles.Add(new RowStyle(SizeType.Absolute,Equals(control.Tag,"direct-row")?Math.Max(height,120):height));
            target.Controls.Add(control,0,target.RowCount++);
        }
        void Group(TableLayoutPanel target,string heading,ProgressionSettings.Rule[] rules)
        {
            Add(target,new Label{Text=heading,Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},32);
            foreach(var rule in rules)
            {
                var field=spec.Fields.Single(f=>f.Key==rule.Key);
                Add(target,DirectRow(spec,new DirectField(field,rule.Original,rule.Original.ToString(),"")),86);
            }
        }
        Group(rows,"New character",ProgressionSettings.Creation);
        Group(rows,"Level-up rewards",ProgressionSettings.Leveling);
        Group(rows,"Attribute effects (player and NPCs)",ProgressionSettings.Effects); Group(rows,"Attribute contributions to linked skills",ProgressionSettings.SkillEffects);
        var limits=new CheckBox{Text="Show allocation limits",Checked=showProgressionLimits,Dock=DockStyle.Fill};
        Add(rows,limits,38);
        var limitRows=new TableLayoutPanel{ColumnCount=1,Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Visible=showProgressionLimits,Margin=new Padding(0)};
        limitRows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        Group(limitRows,"Allocation limits",ProgressionSettings.Limits);
        Add(limitRows,new Label{Text="After character creation, the game keeps its original attribute limit.",Dock=DockStyle.Fill,ForeColor=Muted},34);
        rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rows.Controls.Add(limitRows,0,rows.RowCount++);
        limits.CheckedChanged+=(s,e)=>limitRows.Visible=showProgressionLimits=limits.Checked;
        scroll.Controls.Add(rows);outer.Controls.Add(scroll,0,2);page.Controls.Add(outer);page.Enabled=store!=null;
    }
    private bool includeReference,recipeDetails,featDetails;
    private void ShowLibrary(PanelSpec spec)
    {
        bool feat=spec.Id=="feats";
        var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Margin=new Padding(0)};
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,46));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,60));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,70));outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        outer.Controls.Add(new Label{Text=feat?"Feats":"Crafting recipes",Font=new Font("Segoe UI Semibold",22),Dock=DockStyle.Fill,ForeColor=Ink},0,0);
        outer.Controls.Add(new Label{Text=feat?"Choose a feat to adjust its requirements and available bonuses.":"Select Global crafting settings for extra attachment slots and recipe-wide options, or choose a recipe to edit its requirements, materials and output.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,1);
        var selector=new TableLayoutPanel{ColumnCount=2,RowCount=2,Dock=DockStyle.Fill,Margin=new Padding(0)};
        selector.RowStyles.Add(new RowStyle(SizeType.Absolute,33));selector.RowStyles.Add(new RowStyle(SizeType.Absolute,33));
        selector.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));selector.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));
        var search=new TextBox{PlaceholderText=feat?"Search feats...":"Search recipes or ingredients...",Dock=DockStyle.Fill};
        var list=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,DropDownWidth=500};
        var all=new CheckBox{Text=feat?"Include feats with no editable settings":"Include unavailable blueprints",Checked=includeReference,Dock=DockStyle.Fill,AutoSize=true};
        var count=new Label{Dock=DockStyle.Fill,ForeColor=Muted,TextAlign=ContentAlignment.MiddleRight};
        selector.Controls.Add(search,0,0);selector.Controls.Add(list,1,0);selector.Controls.Add(all,0,1);selector.Controls.Add(count,1,1);outer.Controls.Add(selector,0,2);
        var scroll=new Panel{AutoScroll=true,Dock=DockStyle.Fill,Margin=new Padding(0)};
        var cards=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Margin=new Padding(0),Padding=new Padding(0,0,9,0)};
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));scroll.Controls.Add(cards);outer.Controls.Add(scroll,0,3);
        const string global="global";
        (string Id,string Name)[] shown=[];
        void Add(Control control,int height)
        {
            cards.RowStyles.Add(new RowStyle(SizeType.Absolute,Equals(control.Tag,"direct-row")?Math.Max(height,120):height));
            cards.Controls.Add(control,0,cards.RowCount++);
        }
        void Note(string title,string detail,int height)
        {
            var block=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,ColumnCount=1,RowCount=2,Padding=new Padding(13,8,13,8),Margin=new Padding(0,0,0,8)};
            block.RowStyles.Add(new RowStyle(SizeType.Absolute,30));block.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            block.Controls.Add(new Label{Text=title,Font=new Font("Segoe UI Semibold",12),ForeColor=Ink,Dock=DockStyle.Fill},0,0);
            block.Controls.Add(ReferenceText(detail),0,1);Add(block,height);
        }
        void Render()
        {
            bool prior=rendering;rendering=true;cards.SuspendLayout();
            try
            {
                foreach(Control child in cards.Controls.Cast<Control>().ToArray()){cards.Controls.Remove(child);child.Dispose();}
                cards.RowStyles.Clear();cards.RowCount=0;
                if(list.SelectedIndex<0){Note("No matching results","Try another search or include the full reference catalog.",100);return;}
                string id=shown[list.SelectedIndex].Id;librarySelection[spec.Id]=id;
                if(id==global)
                {
                    Note("Global balancing (optional)","Changes apply across recipes or feats. Individual settings take priority.",100);
                    foreach(var f in spec.Fields)if(f.Key.EndsWith("EnhancementSlots",StringComparison.Ordinal)){int original=f.Key=="shotgunEnhancementSlots"?1:f.Key=="metalArmorEnhancementSlots"?3:2;Add(DirectRow(spec,new DirectField(f,original,original+" slots","slots")),148);}else Add(SettingCard(spec,"",f),148);
                }
                else if(feat)
                {
                    var f=BalanceReferences.Feats.Single(x=>x.id==id);
                    var fields=BalanceReferences.Fields(f).ToArray();
                    var effects=fields.Where(x=>!x.Field.Key.StartsWith("feat.",StringComparison.Ordinal)&&!FeatEffects.WeaponToggle(x.Field.Key)).ToArray();
                    var prerequisites=fields.Where(x=>x.Field.Key.StartsWith("feat.",StringComparison.Ordinal)).ToArray();
                    var heading=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,ColumnCount=2,RowCount=2,Padding=new Padding(12,8,12,8),Margin=new Padding(0,0,0,8)};
                    heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                    heading.RowStyles.Add(new RowStyle(SizeType.Absolute,32));heading.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                    heading.Controls.Add(new Label{Text=f.name,Font=new Font("Segoe UI Semibold",16),Dock=DockStyle.Fill,ForeColor=Ink,AutoEllipsis=true},0,0);
                    var toggle=new CheckBox{Text="Feat details",Checked=featDetails,AutoSize=true,Dock=DockStyle.Fill};
                    heading.Controls.Add(toggle,1,0);
                    var original=new Label{ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
                    void UpdateLevel()
                    {
                        bool modified=prerequisites.Any(p=>values[spec].ContainsKey(("",p.Field.Key)));
                        original.Text=modified
                            ?"Original minimum: "+f.level+" | Numeric prerequisite level: "+BalanceReferences.NumericRequirementLevel(f,values[spec])+". Other prerequisites may raise it."
                            :"Original minimum level: "+f.level+" | "+(f.veteran?"Veteran feat":"Standard feat")+(string.IsNullOrEmpty(f.dlc)?"":" | "+f.dlc);
                    }
                    UpdateLevel();
                    heading.Controls.Add(original,0,1);heading.SetColumnSpan(original,2);Add(heading,116);
                    void Section(string title){Add(new Label{Text=title,Font=new Font("Segoe UI Semibold",12),ForeColor=Ink,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},34);}
                    if(effects.Length>0){Section("Effects");foreach(var field in effects)Add(DirectRow(spec,field),86);}
                    bool hasWeaponRules=fields.Any(x=>FeatEffects.WeaponToggle(x.Field.Key));
                    if(hasWeaponRules){Section("Weapon eligibility");Add(FeatWeaponsRow(spec,f.id),148);}
                    if(prerequisites.Length>0){Section("Requirements");foreach(var field in prerequisites)Add(DirectRow(spec,field,UpdateLevel),120);}
                    if(effects.Length==0&&!hasWeaponRules&&fields.Length>0)Add(new Label{Text="Only prerequisites are editable for this feat. Its effects and weapon eligibility are unchanged.",ForeColor=Muted,Dock=DockStyle.Fill},58);
                    if(fields.Length==0)Add(new Label{Text="This feat has no editable settings.",ForeColor=Muted,Dock=DockStyle.Fill},38);
                    if(featDetails||fields.Length==0)
                    {
                        Note("Original description",f.description??"No description available.",145);
                        Note("Original prerequisites",f.requirements.Length==0?"No listed prerequisites.":string.Join("\r\n",f.requirements.Select(r=>r.text)),Math.Min(240,75+f.requirements.Length*26));
                    }
                    toggle.CheckedChanged+=(s,e)=>{featDetails=toggle.Checked;Render();};
                }
                else
                {
                    var r=BalanceReferences.Recipes.Single(x=>x.id==id);
                    var fields=BalanceReferences.Fields(r).ToArray();
                    var skills=fields.Where(f=>f.Field.Key.Contains(".skill.")).ToArray();
                    var materials=fields.Where(f=>f.Field.Key.Contains(".ingredient.")).ToArray();
                    var outputs=fields.Where(f=>f.Field.Key.EndsWith(".output.quantity")).ToArray();
                    void Heading(string title)
                    {
                        Add(new Label{Text=title,Font=new Font("Segoe UI Semibold",12),ForeColor=Ink,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(2,0,0,0)},34);
                    }
                    var intro=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,ColumnCount=2,RowCount=2,Padding=new Padding(12,8,12,8),Margin=new Padding(0,0,0,8)};
                    intro.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));intro.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                    intro.RowStyles.Add(new RowStyle(SizeType.Absolute,32));intro.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                    intro.Controls.Add(new Label{Text=r.name,Font=new Font("Segoe UI Semibold",16),Dock=DockStyle.Fill,ForeColor=Ink,AutoEllipsis=true},0,0);
                    var detailToggle=new CheckBox{Text="Recipe details",Checked=recipeDetails,AutoSize=true,Dock=DockStyle.Fill,Margin=new Padding(6,0,0,0)};
                    intro.Controls.Add(detailToggle,1,0);
                    var info=new Label{Text=r.samples.Length>1?"Original skill values shown at frame quality 20 / 40 / 60. Other components can change requirements.":r.category is "Weapons" or "Armor"?"Equipment needs specific components. Original skills depend on the parts used.":"Edit the cost or amount produced per crafting batch.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
                    intro.Controls.Add(info,0,1);intro.SetColumnSpan(info,2);Add(intro,100);
                    if(skills.Length>0){Heading("Required skills");foreach(var f in skills)Add(DirectRow(spec,f),82);}
                    if(outputs.Length>0){Heading("Output");foreach(var f in outputs)Add(DirectRow(spec,f),82);}
                    Heading("Ingredients");
                    foreach(var ingredient in r.ingredients)
                    {
                        var field=materials.FirstOrDefault(f=>f.Field.Key.EndsWith(".ingredient."+ingredient.key,StringComparison.Ordinal));
                        if(field!=null){Add(DirectRow(spec,field),82);continue;}
                        var fixedRow=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,ColumnCount=3,RowCount=1,Margin=new Padding(0,0,0,5),Padding=new Padding(12,2,12,2)};
                        fixedRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));fixedRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30));fixedRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
                        fixedRow.Controls.Add(new Label{Text=BalanceReferences.IngredientName(r,ingredient),ForeColor=Ink,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);
                        fixedRow.Controls.Add(new Label{Text=ingredient.count+" required"+(ingredient.optional?" if used":""),ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},1,0);
                        fixedRow.Controls.Add(new Label{Text="Fixed component",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},2,0);
                        Add(fixedRow,42);
                    }
                    if(materials.Length==0)
                        Add(new Label{Text="Required parts cannot be removed; there is no adjustable material quantity for this recipe.",ForeColor=Muted,Dock=DockStyle.Fill},58);
                    if(recipeDetails)
                    {
                        Note("Blueprint information",r.description??"",110);
                        if(r.samples.Length>0)Note("Original crafting results",string.Join("\r\n\r\n",r.samples.Select(s=>(s.quality==0?"Components":"Frame quality "+s.quality)+": "+string.Join(", ",s.components??Array.Empty<string>())+"\r\n"+string.Join(", ",s.requirements.Select(p=>p.Key+" "+p.Value))+" | Produces "+(s.outputs==null?s.output.ToString():string.Join(", ",s.outputs.Select(o=>o.count+" x "+o.name))))),r.samples.Length>1?200:130);
                        else Note("Unavailable components","The required parts are not present in the installed game catalog.",90);
                        Note("Batch information","Base output multiplier: "+r.batch+" | Maximum batches: "+r.maxBatches+" | Disassembly: "+(r.disassemble?"Yes":"No"),90);
                    }
                    detailToggle.CheckedChanged+=(s,e)=>{recipeDetails=detailToggle.Checked;Render();};
                }
                scroll.AutoScrollPosition=Point.Empty;
            }
            finally{cards.ResumeLayout();rendering=prior;}
        }
        void Fill()
        {
            string old=librarySelection.GetValueOrDefault(spec.Id);
            var options=feat?BalanceReferences.Feats.Where(f=>(includeReference||BalanceReferences.Fields(f).Any())&&(f.name+" "+f.description).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).Select(f=>(f.id,f.name)):
                BalanceReferences.Recipes.Where(r=>(includeReference||BalanceReferences.Fields(r).Any())&&(r.name+" "+r.category+" "+string.Join(" ",r.ingredients.Select(i=>i.label))).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).Select(r=>(r.id,r.name));
            shown=(feat?options.Concat(string.IsNullOrWhiteSpace(search.Text)?new[]{(global,"Additional feat settings")}:Array.Empty<(string,string)>()):new[]{(global,"Global crafting settings")}.Concat(options)).ToArray();
            count.Text=(shown.Count(x=>x.Id!=global))+" results";
            list.Items.Clear();list.Items.AddRange(shown.Select(x=>x.Name).ToArray());
            int index=Array.FindIndex(shown,x=>x.Id==old);
            bool searching=!string.IsNullOrWhiteSpace(search.Text);
            if(!feat&&searching&&(index<0||old==global))
                index=Array.FindIndex(shown,x=>x.Id!=global);
            else if(index<0&&!searching&&shown.Length>0)index=0;
            list.SelectedIndex=index;
            if(index<0)Render();
        }
        list.SelectedIndexChanged+=(s,e)=>Render();search.TextChanged+=(s,e)=>Fill();all.CheckedChanged+=(s,e)=>{includeReference=all.Checked;Fill();};Fill();
        page.Controls.Add(outer);page.Enabled=store!=null;
    }
    private static Control ReferenceText(string detail)
    {
        var scroll=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,AutoScroll=true,Margin=new Padding(0)};
        var label=new Label{Text=detail,UseMnemonic=false,ForeColor=Muted,BackColor=Color.White,AutoSize=true,Location=new Point(0,0),TabStop=false};
        scroll.SizeChanged+=(s,e)=>label.MaximumSize=new Size(Math.Max(1,scroll.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-4),0);
        scroll.Controls.Add(label);return scroll;
    }
    private Control DirectRow(PanelSpec spec,DirectField direct,Action changed=null)
    {
        var f=direct.Field;var key=("",f.Key);
        bool has=values[spec].TryGetValue(key,out var raw);
        var row=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,ColumnCount=2,RowCount=3,Tag="direct-row",Margin=new Padding(0,0,0,6),Padding=new Padding(12,7,12,7)};
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,232));
        row.RowStyles.Add(new RowStyle(SizeType.Absolute,32));row.RowStyles.Add(new RowStyle(SizeType.Absolute,28));row.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        row.Controls.Add(new Label{Text=f.Label,Font=new Font("Segoe UI Semibold",11),ForeColor=Ink,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);
        row.Controls.Add(new Label{Text="Original: "+direct.Reference,ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,1);
        var custom=new CheckBox{Tag=f.Key,Text="Customize",Checked=has,AutoSize=true,Dock=DockStyle.Fill,ForeColor=Ink};
        row.Controls.Add(custom,1,0);
        var explanation=new Label{Text=f.Detail,ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
        row.Controls.Add(explanation,0,2);
        var input=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=new Padding(0)};
        decimal scale=direct.Decimals==2?100m:1m;
        var original=Math.Clamp(direct.Original,f.Min,f.Max)/scale;
        var number=new NumericUpDown{Tag=f.Key,Minimum=f.Min/scale,Maximum=f.Max/scale,DecimalPlaces=direct.Decimals,Increment=1m/scale,
            Value=has?decimal.Parse(raw,System.Globalization.CultureInfo.InvariantCulture)/scale:original,Width=128,Enabled=has,Font=new Font("Segoe UI",11),Margin=new Padding(0,2,0,0)};
        string Encoded() => (number.Value*scale).ToString("0",System.Globalization.CultureInfo.InvariantCulture);
        var reset=new Button{Text="Reset",AutoSize=true,MinimumSize=new Size(70,32),Enabled=has,Margin=new Padding(4,2,0,0),FlatStyle=FlatStyle.Standard};
        number.Visible=reset.Visible=direct.ShowOriginalValue||has;
        input.Controls.Add(number);input.Controls.Add(reset);row.Controls.Add(input,1,1);row.SetRowSpan(input,2);
        void PaintState() => row.BackColor=custom.Checked?Color.FromArgb(232,243,243):Color.White;
        PaintState();
        custom.CheckedChanged+=(s,e)=>{
            number.Enabled=reset.Enabled=custom.Checked;
            number.Visible=reset.Visible=direct.ShowOriginalValue||custom.Checked;
            PaintState();
            if(custom.Checked)values[spec][key]=Encoded();
            else {values[spec].Remove(key);number.Value=original;}
            MarkDirty();changed?.Invoke();
        };
        number.ValueChanged+=(s,e)=>{if(custom.Checked){values[spec][key]=Encoded();MarkDirty();changed?.Invoke();}};
        reset.Click+=(s,e)=>custom.Checked=false;
        tips.SetToolTip(number,(f.Max==int.MaxValue?"No editor cap beyond the game's signed 32-bit integer range.":$"Allowed: {number.Minimum} to {number.Maximum} {direct.Unit}").TrimEnd());
        return row;
    }
    private bool Applicable(PanelSpec spec,string section,Field f)
    {
        if(f.Key is "damageMin" or "damageMax")return WeaponReferences.Find(section)?.SingleDamage==true;
        if(!spec.Sectioned||spec.Id=="melee"||f.Key is "damagePercent" or "baseAttackAp")return true;
        if(values[spec].ContainsKey((section,f.Key)))return true;
        if(spec.Id=="firearms" && (f.Key is "optimalRangePercent" or "maximumRangePercent"))return false;
        if(spec.Id=="firearms" && (f.Key is "optimalRangeTiles" or "maximumRangeTiles"))return true;
        var group=section.StartsWith("category:")?section:Friendly.Group(section);
        if(f.Key=="batteryCapacityPercent")return group=="category:energy";
        if(group is "category:pistol" or "category:smg" or "category:assaultRifle" or "category:sniper")return true;
        if(group is "category:crossbow" or "category:energy" or "category:shotgun")
            return f.Key is "criticalChance" or "criticalDamageBonus" or "precisionBonus" or "optimalRangePercent" or "reloadCostPercent" ||
                group=="category:shotgun" && (section=="category:shotgun"||section=="subtype:Shotgun_Combat"||WeaponReferences.Find(section)?.subtype=="Shotgun_Combat") &&
                f.Key is "burstPrecision" or "extraBurstRounds";
        return false;
    }
    private static bool Basic(Field f)=>f.Key is "damageMin" or "damageMax" or "damagePercent" or "baseAttackAp" or "criticalChance" or "criticalDamageBonus" or "reloadCostPercent" or "optimalRangePercent" or "maximumRangePercent" or "optimalRangeTiles" or "maximumRangeTiles" or "batteryCapacityPercent";
    private Control SettingCard(PanelSpec spec,string section,Field f,DirectField direct=null)
    {
        var card=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,ColumnCount=2,RowCount=1,Padding=new Padding(13,9,12,9),Margin=new Padding(0,0,0,9)};
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,230));
        var left=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0)};
        left.RowStyles.Add(new RowStyle(SizeType.Absolute,31));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        left.Controls.Add(new Label{Text=direct==null?Friendly.Title(f):f.Label,Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill,ForeColor=Ink},0,0);
        left.Controls.Add(new Label{Text=direct!=null?"Original: "+direct.Reference+". "+f.Detail:(WeaponReferences.Find(section) is WeaponReference original?"Original: "+original.Value(f)+".  ":"")+Friendly.Explain(f),ForeColor=Muted,Dock=DockStyle.Fill,Margin=new Padding(0,2,12,0)},0,1);
        var right=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(0)};
        right.RowStyles.Add(new RowStyle(SizeType.Absolute,27));right.RowStyles.Add(new RowStyle(SizeType.Absolute,33));right.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var reference=WeaponReferences.Find(section);
        var key=(section,f.Key);bool has=values[spec].TryGetValue(key,out var raw);
        var custom=new CheckBox{Tag=f.Key,Text="Customize",Checked=has,Dock=DockStyle.Fill,ForeColor=Ink,Margin=new Padding(0)};
        var input=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=new Padding(0)};
        bool tileRange=f.Key is "optimalRangeTiles" or "maximumRangeTiles";
        decimal initial=tileRange&&reference!=null?Math.Clamp((decimal)(f.Key=="maximumRangeTiles"?reference.maxRange:reference.range>0?reference.range:reference.maxRange),f.Min,f.Max):direct?.Original??reference?.Initial(f)??Friendly.Suggested(f);
        var number=new NumericUpDown{Tag=f.Key,Minimum=f.Min,Maximum=f.Max,DecimalPlaces=tileRange?2:0,Increment=tileRange?.25m:1m,Value=has?decimal.Parse(raw,System.Globalization.CultureInfo.InvariantCulture):initial,Width=100,Enabled=has,Font=new Font("Segoe UI",12),Margin=new Padding(0,0,6,0)};
        var unit=new Label{Text=direct?.Unit??Friendly.Unit(f),AutoSize=true,Padding=new Padding(0,5,0,0),ForeColor=Muted};
        input.Controls.Add(number);input.Controls.Add(unit);
        var info=new Label{Dock=DockStyle.Fill,ForeColor=Muted,Font=new Font("Segoe UI",9),Margin=new Padding(0)};
        string Inherited()
        {
            var parents=new List<string>();
            if(section.StartsWith("variant:")){var parts=section[8..].Split('@');parents.Add("model:"+parts[0]);parents.Add("subtype:"+parts[1]);}
            else if((section.StartsWith("weapon:")||section.StartsWith("crafted:"))&&reference!=null)parents.Add("subtype:"+reference.subtype);
            var group=spec.Sectioned?Friendly.Group(section):"";
            if(group.Length>0)parents.Add(group);
            foreach(var parent in parents)if(values[spec].TryGetValue((parent,f.Key),out var inherited))return inherited;
            return null;
        }
        string DefaultText()
        {
            if(spec.Sectioned&&section.StartsWith("model:"))return "Default: varies by caliber / group.";
            var inherited=Inherited();if(inherited!=null)return "Inherited: "+inherited+" "+Friendly.Unit(f);
            if(tileRange&&reference!=null)return "Default: "+initial.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" tiles (original game).";
            if(Friendly.Multiplier(f))return "Default: 100% (original game).";
            if(direct!=null)return "Default: original "+direct.Original+" "+direct.Unit+" (see reference).";
            if(reference!=null && f.Key is "damageMin" or "damageMax")return "Default: "+reference.Value(f)+" damage.";
            if(!spec.Sectioned)return "Default: "+Friendly.Suggested(f)+" "+Friendly.Unit(f)+".";
            return "Default: game value.";
        }
        void Update()
        {
            number.Enabled=custom.Checked;input.Visible=custom.Checked;
            info.Text=custom.Checked?"Allowed: "+f.Min+" to "+f.Max+" "+(direct?.Unit??Friendly.Unit(f)):DefaultText();
            if(reference!=null && f.Key=="damagePercent" && custom.Checked && System.Text.RegularExpressions.Regex.Match(reference.damage,@"^(\d+)-(\d+) Mechanical$") is {Success:true} match)info.Text="Estimated: "+Math.Round(int.Parse(match.Groups[1].Value)*number.Value/100,MidpointRounding.AwayFromZero)+"â€“"+Math.Round(int.Parse(match.Groups[2].Value)*number.Value/100,MidpointRounding.AwayFromZero)+" damage.";
            custom.Text=custom.Checked?"Custom value":"Use custom value";
        }
        custom.CheckedChanged+=(s,e)=>{
            if(custom.Checked){var inherited=Inherited();if(inherited!=null&&!section.StartsWith("model:"))number.Value=decimal.Parse(inherited,System.Globalization.CultureInfo.InvariantCulture);values[spec][key]=number.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);}else values[spec].Remove(key);
            Update();MarkDirty();
        };
        number.ValueChanged+=(s,e)=>{if(custom.Checked){values[spec][key]=number.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);Update();MarkDirty();}};
        tips.SetToolTip(number,"Allowed: "+f.Min+" to "+f.Max+" "+Friendly.Unit(f)+".");
        right.Controls.Add(custom,0,0);right.Controls.Add(input,0,1);right.Controls.Add(info,0,2);
        card.Controls.Add(left,0,0);card.Controls.Add(right,1,0);Update();return card;
    }    private void Run(Action action)
    {
        try{action();}
        catch(Exception e){status.Text="Operation failed: "+e.Message;MessageBox.Show(this,e.Message,"Underrail Balance Editor",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    private bool Discard()=>MessageBox.Show(this,"Discard unsaved changes?","Unsaved changes",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes;
    private void SetEnabled(bool enabled){page.Enabled=enabled;armorNav.Enabled=enabled;foreach(var b in nav.Values)b.Enabled=enabled;foreach(var b in targetButtons)b.Enabled=enabled;}
    private void UpdateTitle()=>Text="Underrail Balance Editor"+(dirty?" *":"");
    private void OpenTarget()
    {
        if(dirty&&!Discard())return;
        using var dialog=new FolderBrowserDialog{Description="Select the separate prepared Underrail game copy",UseDescriptionForTitle=true,SelectedPath=store?.Root??""};
        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        var selected=new ProfileStore(dialog.SelectedPath);
        if(File.Exists(GamePreparation.Payload)&&GamePreparation.UpdatePreparedPlugin(selected))
            MessageBox.Show(this,"The balance plugin was updated. Your saved settings and game saves were not changed.","Update complete",MessageBoxButtons.OK,MessageBoxIcon.Information);
        LoadStore(selected);
    }
    private void Reload(){if(!dirty||Discard())LoadStore(store);}
    private void LoadStore(ProfileStore next)
    {
        var snapshot=next.Snapshot();WeaponReferences.Load(next.ReadWeaponReference());BalanceReferences.Load(next.ReadBalanceReference());
        ItemReferences.Load(next.ReadItemReference());
        PsiReferences.Load(next.ReadPsiReference());
        MerchantReferences.Load(next.ReadMerchantReference());
        foreach(var spec in Catalog.Panels.Where(p=>p.Sectioned))if(!spec.Selectors.Contains(selections[spec]))selections[spec]=spec.Selectors[0];
        var decoded=Catalog.Panels.ToDictionary(p=>p,p=>snapshot[p.FileName]==null?new Dictionary<(string,string),string>():ProfileCodec.Decode(p,snapshot[p.FileName]));
        loading=true;
        try
        {
            store=next;zoneAreas=null;
            Populate(decoded);
            loaded=snapshot;dirty=false;forceEmpty.Clear();SetEnabled(true);
            target.Text="Game ready  |  "+Path.GetFileName(store.Root);tips.SetToolTip(target,store.Root);
            status.Text="Loaded balance profiles. Game must be closed before applying changes.";
            if(LegacyActive("firearms")||LegacyActive("melee"))status.Text="Older weapon settings are active. Reset that weapon page or choose custom values to replace them.";
            UpdateTitle();
        }
        finally{loading=false;}
    }
    private void Populate(Dictionary<PanelSpec,Dictionary<(string,string),string>> decoded)
    {
        foreach(var spec in Catalog.Panels)values[spec]=new(decoded[spec]);
        ShowPage(current);
    }    private void ImportPreset()
    {
        if(dirty&&!Discard())return;
        using var dialog=new OpenFileDialog{Filter="Underrail balance preset (*.ube.json)|*.ube.json|JSON files (*.json)|*.json",CheckFileExists=true};
        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        if(new FileInfo(dialog.FileName).Length>ProfileBundle.MaximumBytes)throw new InvalidDataException("The preset exceeds 1 MiB.");
        var bundle=ProfileBundle.Decode(File.ReadAllBytes(dialog.FileName));
        var decoded=Catalog.Panels.ToDictionary(p=>p,p=>bundle[p.FileName]==null?new Dictionary<(string,string),string>():ProfileCodec.Decode(p,bundle[p.FileName]));
        loading=true;
        try
        {
            Populate(decoded);
            forceEmpty.Clear();
            foreach(var p in Catalog.Panels.Where(p=>p.Sectioned))
                if(LegacyActive(p.Id))forceEmpty.Add(p.Id);
            dirty=true;UpdateTitle();UpdateSummary();status.Text="Preset imported. Save changes to activate it.";
        }
        finally{loading=false;}
    }
    private void ExportPreset()
    {
        var bytes=ProfileBundle.Encode(Collect());
        using var dialog=new SaveFileDialog{Filter="Underrail balance preset (*.ube.json)|*.ube.json",DefaultExt="ube.json",AddExtension=true,OverwritePrompt=true,FileName="balance.ube.json"};
        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        File.WriteAllBytes(dialog.FileName,bytes);
        status.Text="Preset exported. No game profiles changed.";
    }
    private Dictionary<string,byte[]> Collect()
    {
        var output=new Dictionary<string,byte[]>();
        foreach(var spec in Catalog.Panels)
        {
            var encoded=ProfileCodec.Encode(spec,values[spec]);
            // Keep byte-identical existing profiles if their effective grid values did not change.
            var old=loaded[spec.FileName];
            if(old!=null)
            {
                var oldCanonical=ProfileCodec.Encode(spec,ProfileCodec.Decode(spec,old));
                output[spec.FileName]=ProfileStore.Equal(oldCanonical,encoded)?old:encoded;
            }
            else output[spec.FileName]=!forceEmpty.Contains(spec.Id)&&ProfileCodec.Decode(spec,encoded).Count==0?null:encoded;
        }
        return output;
    }
    private void Apply()
    {
        var changes=Collect();
        bool legacy=(loaded["underrailbalance.pistol.cfg"]!=null&&loaded["underrailbalance.firearms.cfg"]==null&&changes["underrailbalance.firearms.cfg"]!=null)||
                    (loaded["underrailbalance.weapon.cfg"]!=null&&loaded["underrailbalance.melee.cfg"]==null&&changes["underrailbalance.melee.cfg"]!=null);
        if(legacy&&MessageBox.Show(this,"A modern weapon profile will supersede an existing legacy profile. The legacy file will be preserved, but its rules will no longer apply. Continue?","Legacy profile precedence",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
        var backup=store.Apply(loaded,changes);
        LoadStore(store);
        status.Text=backup==null?"No profile changes.":"Changes saved. Previous settings backed up automatically.";
    }
    private bool LegacyActive(string id)=>id=="firearms"?loaded["underrailbalance.firearms.cfg"]==null&&loaded["underrailbalance.pistol.cfg"]!=null:
        id=="melee"&&loaded["underrailbalance.melee.cfg"]==null&&loaded["underrailbalance.weapon.cfg"]!=null;
    private void ResetTab()
    {
        var spec=current;
        if(MessageBox.Show(this,"Restore all "+(armorView?"Armor":nav[spec].Text)+" settings to the original game defaults? Save changes to apply.","Reset this page",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        if(spec.Id=="items")
          {
              // Armor and Items share one profile; page reset must not erase the other view.
              var keys=values[spec].Keys.Where(k=>IsArmorItemSetting(k.Key)==armorView).ToArray();
              foreach(var key in keys)values[spec].Remove(key);
          }
          else foreach(var reset in spec.Sectioned?Catalog.Panels.Where(p=>p.Sectioned):new[]{spec}){if(LegacyActive(reset.Id))forceEmpty.Add(reset.Id);values[reset].Clear();}
          MarkDirty();ShowPage(spec);
    }    private void Restore()
    {
        if(dirty&&!Discard())return;
        var backups=store.Backups();
        if(backups.Length==0){MessageBox.Show(this,"No profile backups exist for this game copy.");return;}
        using var picker=new Form{Text="Restore profile snapshot",Size=new Size(680,360),StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false};
        var list=new ListBox{Dock=DockStyle.Fill};list.Items.AddRange(backups.Select(Path.GetFileName).ToArray());list.SelectedIndex=0;
        var confirm=new Button{Text="Restore selected backup",Dock=DockStyle.Bottom,Height=40,DialogResult=DialogResult.OK};
        picker.Controls.Add(list);picker.Controls.Add(confirm);picker.AcceptButton=confirm;
        if(picker.ShowDialog(this)!=DialogResult.OK||list.SelectedIndex<0)return;
        if(MessageBox.Show(this,"Restore these settings? Your current settings will be backed up first. This does not undo changes already saved in the game.","Restore profiles",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
        var backup=store.Apply(loaded,store.ReadBackup(backups[list.SelectedIndex]));
        LoadStore(store);status.Text=backup==null?"Snapshot already matches.":"Restored. Previous state backed up.";
    }
    private void Launch(bool modded)
    {
        if(dirty && modded)
        {
            if(MessageBox.Show(this,"Save your changes and start Underrail?","Play with changes",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            Apply();if(dirty)return;
        }
        if(dirty)throw new InvalidOperationException("Save changes or reload your settings before playing.");
        store.ValidateTarget();store.EnsureClosed();store.CheckCurrent(loaded);
        if(MessageBox.Show(this,"This working copy may share Underrail's normal save directory. Use disposable saves. Launch "+(modded?"with the modded loader":"the vanilla executable directly")+"?","Launch Underrail",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
        if(modded&&File.Exists(GamePreparation.Payload))GamePreparation.UpdatePreparedPlugin(store);
        var exe=Path.Combine(store.Root,modded?"BepInEx.NET.Framework.Launcher.exe":"underrail.exe");
        Process.Start(new ProcessStartInfo(exe){WorkingDirectory=store.Root,UseShellExecute=true});
        status.Text="Game launched. Close it before applying changes.";
    }
    internal void OpenCopy(string path)=>LoadStore(new ProfileStore(path));
    internal void TestLoad(ProfileStore next)=>LoadStore(next);
    internal Dictionary<string,byte[]> TestCollect()=>Collect();
    internal void TestEdit(string id,int row,string column,string value)
    {
        var spec=Catalog.Panels.Single(p=>p.Id==id);
        var key=spec.Sectioned?(spec.Selectors[row],column):("",spec.Fields[row].Key);
        if(string.IsNullOrEmpty(value))values[spec].Remove(key);else values[spec][key]=value;
    }
    internal void TestPages(){foreach(var spec in Catalog.Panels)ShowPage(spec);}
    internal void TestDefaultMeleeTypes()
    {
        var spec=Catalog.Panels.Single(p=>p.Id=="melee");
        var previous=new Dictionary<(string Section,string Key),string>(values[spec]);
        try
        {
            values[spec].Clear();advanced=false;
            foreach(var section in spec.BaseSelectors.Where(x=>x.StartsWith("subtype:")))
            {
                selections[spec]=section;ShowPage(spec);
                if(current!=spec||selections[spec]!=section)throw new InvalidOperationException("Default melee type missing: "+section);
                var controls=Children(page).OfType<NumericUpDown>().ToArray();
                foreach(var key in new[]{"damagePercent","baseAttackAp"})
                    if(controls.Count(c=>Equals(c.Tag,key))!=1)throw new InvalidOperationException("Melee control missing: "+section+" / "+key);
            }
        }
        finally{values[spec].Clear();foreach(var pair in previous)values[spec].Add(pair.Key,pair.Value);}
    }
    internal int TestDefaultRangeControls()
    {
        var spec=Catalog.Panels.Single(p=>p.Id=="firearms");
        advanced=false;
        var sections=spec.Selectors.Where(x=>(x.StartsWith("category:")&&x!="category:fusion")||x.StartsWith("variant:")||x.StartsWith("weapon:")||x.StartsWith("crafted:")).Distinct().ToArray();
        foreach(var section in sections)
        {
            selections[spec]=section;ShowPage(spec);
            if(current!=spec||selections[spec]!=section)throw new InvalidOperationException("Weapon selection mismatch: "+section);
            var controls=Children(page).OfType<NumericUpDown>().ToArray();
            foreach(var key in new[]{"optimalRangeTiles","maximumRangeTiles"})
                if(controls.Count(c=>Equals(c.Tag,key))!=1)throw new InvalidOperationException("Default range control missing: "+section+" / "+key);
            if(!controls.Take(2).Select(c=>c.Tag).SequenceEqual(new object[]{"optimalRangeTiles","maximumRangeTiles"}))
                throw new InvalidOperationException("Range controls must be first: "+section);
        }
        return sections.Length;
    }
    private static IEnumerable<Control> Children(Control parent)
    {
        foreach(Control child in parent.Controls){yield return child;foreach(var nested in Children(child))yield return nested;}
    }
    internal void TestControl(string id,string section,string key,decimal? value)
    {
        var spec=Catalog.Panels.Single(p=>p.Id==id);
        if(spec.Sectioned)selections[spec]=section;
        else if(id=="crafting"||id=="feats"||id=="economy")librarySelection[id]=section==""?"global":section;
        else if(id is "items" or "loot" or "psi"){if(id=="items")armorView=section.StartsWith("generatedArmor.",StringComparison.Ordinal)||ItemReferences.Items.Any(i=>i.key==section&&i.armor!=null);librarySelection[armorView&&id=="items"?"armor":id]=section;}
        if(id=="progression"&&ProgressionSettings.Limits.Any(r=>r.Key==key))showProgressionLimits=true;
        advanced=true;ShowPage(spec);
        var controls=Children(page).ToArray();
        var toggle=controls.OfType<CheckBox>().Single(c=>Equals(c.Tag,key));
        if(id=="feats"&&FeatEffects.WeaponToggle(key))
        {
            var rule=FeatEffects.Rules.Single(r=>r.Key==key);
            toggle.Checked=value.HasValue?value.Value==1:rule.Original==1;
            if(!value.HasValue)values[spec].Remove(("",key));
            else values[spec][("",key)]=value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            MarkDirty();return;
        }
        var number=controls.OfType<NumericUpDown>().Single(c=>Equals(c.Tag,key));
        if(value.HasValue){toggle.Checked=true;number.Value=value.Value;}
        else toggle.Checked=false;
    }
    internal void TestFeatLevelPreview()
    {
        var feat=Catalog.Panels.Single(p=>p.Id=="feats");
        var previous=new Dictionary<(string Section,string Key),string>(values[feat]);
        try
        {
            values[feat].Remove(("","feat.q1.ability.0"));
            values[feat].Remove(("","feat.q1.skill.1"));
            librarySelection["feats"]="q1";ShowPage(feat);
            if(!Children(page).OfType<Label>().Any(l=>l.Text.StartsWith("Original minimum level: 12")))
                throw new InvalidDataException("Bullet Time original minimum label missing.");
            TestControl("feats","q1","feat.q1.skill.1",69);
            if(!Children(page).OfType<Label>().Any(l=>l.Text.Contains("Numeric prerequisite level: 11")))
                throw new InvalidDataException("Bullet Time level estimate did not update.");
            TestControl("feats","q1","feat.q1.skill.1",null);
            if(!Children(page).OfType<Label>().Any(l=>l.Text.StartsWith("Original minimum level: 12")))
                throw new InvalidDataException("Bullet Time level label did not reset.");
        }
        finally{values[feat]=previous;}
    }
    internal void TestPagePreview(string id,string prefix)
    {
        armorView=id=="armor";
        ShowPage(Catalog.Panels.Single(p=>p.Id==(armorView?"items":id)));
        Show();
        if(id=="zones")TestZoneControls(prefix);
        foreach(var size in new[]{MinimumSize,new Size(1210,850)})
        {
            Size=size;PerformLayout();Application.DoEvents();
            using var bitmap=new Bitmap(Width,Height);
            DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
            bitmap.Save(prefix+"-"+Width+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
        Hide();
    }
    internal void TestPreview(string path)
    {
        ShowPage(Catalog.Panels.Single(p=>p.Id=="firearms"));
        Show();Application.DoEvents();PerformLayout();Application.DoEvents();
        using var bitmap=new Bitmap(Width,Height);
        DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
        bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);
        Hide();
    }
}