using System.Globalization;
using UnderrailBalance.Plugin;

namespace UnderrailBalance.Editor;

internal sealed partial class EditorForm
{
    private static bool IsArmorItemSetting(string key)=>ItemSettings.GeneratedArmorKey(key)||ItemReferences.Items.Any(i=>i.armor!=null&&key.StartsWith("item."+i.key+".",StringComparison.Ordinal));
    private void ShowItems(PanelSpec spec)
    {
        var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Margin=new Padding(0)};
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        outer.Controls.Add(new Label{Text=armorView?"Armor":spec.Title,Font=new Font("Segoe UI Semibold",22),ForeColor=Ink,Dock=DockStyle.Fill},0,0);
        outer.Controls.Add(new Label{Text=armorView?"Choose generated armor to scale native stats, or predefined armor to edit its individual base values.":"Choose an item to change its weight and base value. Armor with combat statistics has its own page.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,1);
        var controls=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0)};
        controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,98));
        controls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));
        controls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));
        var search=new TextBox{PlaceholderText="Name or category",Dock=DockStyle.Fill,AccessibleName="Search items"};
        var list=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,AccessibleName="Items"};
        controls.Controls.Add(new Label{Text="Search items",ForeColor=Muted,Dock=DockStyle.Fill,Padding=new Padding(3,4,0,0)},0,0);
        controls.Controls.Add(search,1,0);controls.Controls.Add(list,2,0);outer.Controls.Add(controls,0,2);
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=new Padding(0)};
        var details=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Margin=new Padding(0),Padding=new Padding(0,0,16,0)};
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        scroll.Controls.Add(details);outer.Controls.Add(scroll,0,3);page.Controls.Add(outer);page.Enabled=store!=null;
        var pool=ItemReferences.Items.Where(i=>(i.armor!=null)==armorView).ToArray();
        string view=armorView?"armor":spec.Id;
        var duplicateNames=pool.GroupBy(i=>i.name,StringComparer.CurrentCultureIgnoreCase).Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        ItemReference[] visible=[];
        string[] generated=[];
        string GroupLabel(string group)=>group switch{
            "all"=>"All generated armor","body"=>"All generated body armor","head"=>"All generated headgear","feet"=>"All generated footwear",
            "leather"=>"Crafted leather armor","metal"=>"Crafted metal armor","tacticalVest"=>"Crafted tactical vests","riotGear"=>"Crafted riot gear",
            "metalHelmet"=>"Crafted metal helmets","balaclava"=>"Crafted balaclavas","greaves"=>"Crafted greaves","boots"=>"Crafted boots",
            "tabi"=>"Crafted tabi boots (recognized models)",_=>group};
        bool filling=false;
        void Add(Control control,int height)
        {
            details.RowStyles.Add(new RowStyle(SizeType.Absolute,Equals(control.Tag,"direct-row")?Math.Max(height,120):height));
            details.Controls.Add(control,0,details.RowCount++);
        }
        void Text(string text,int height,bool heading=false) => Add(new Label{Text=text,ForeColor=heading?Ink:Muted,Dock=DockStyle.Fill,UseMnemonic=false,
            TextAlign=ContentAlignment.MiddleLeft,Font=heading?new Font("Segoe UI Semibold",14):null},height);
        void Render()
        {
            foreach(Control child in details.Controls.Cast<Control>().ToArray())child.Dispose();
            details.RowStyles.Clear();details.RowCount=0;
            if(list.SelectedIndex>=0&&list.SelectedIndex<generated.Length)
            {
                string group=generated[list.SelectedIndex];
                librarySelection[view]="generatedArmor."+group;
                Text(GroupLabel(group),37,true);
                Text("Scales original defenses while preserving quality, materials and components. Individual armor types override their slot, which overrides All generated armor. Reset a field to inherit broader settings.",64);
                if(group=="tabi")Text("Recognized tabi appearances only; other variants inherit the footwear settings.",42);
                foreach(string property in ItemSettings.GeneratedArmorProperties)
                {
                    string label=property=="resistancePercent"?"Damage resistance multiplier":property=="thresholdPercent"?"Damage threshold multiplier":"Armor penalty multiplier";
                    string detail=property=="penaltyPercent"?"100% = original; 50% halves native penalty before character modifiers.":"100% = original; 150% adds 50% to each native damage type. Zero stays zero.";
                    var inheritedValues=values[spec].Where(p=>ItemSettings.GeneratedArmorKey(p.Key.Item2)&&p.Key.Item2!="generatedArmor."+group+"."+property)
                        .ToDictionary(p=>p.Key.Item2,p=>int.Parse(p.Value,CultureInfo.InvariantCulture),StringComparer.OrdinalIgnoreCase);
                    int inherited=ItemSettings.ResolveGeneratedArmorPercent(inheritedValues,group,property);
                    if(inherited!=100)detail+=" Inherited when reset: "+inherited+"%.";
                    Add(DirectRow(spec,new DirectField(new Field("generatedArmor."+group+"."+property,label,0,300,detail),inherited,"100% (native)","%")),86);
                }
                var referenceName=ItemSettings.ArmorReferenceName(group);
                if(referenceName!=null)
                {
                    Text("Quality 40 reference targets",38,true);
                    Text("Reference recipe: "+referenceName+". Enter desired stats for this sample; other qualities and materials scale relative to their native values. A target overrides the matching multiplier. Reset to inherit.",80);
                    foreach(string property in ItemSettings.ArmorTargetProperties)
                    {
                        if(!ItemSettings.TryArmorReference(group,property,out int original))continue;
                        string key="generatedArmor."+group+"."+property;
                        ItemSettings.GeneratedArmorKey(key,out int max);
                        bool threshold=property.StartsWith("q40Threshold",StringComparison.Ordinal);
                        string label=property=="q40Penalty"?"Armor penalty":threshold?property.Substring("q40Threshold".Length)+" threshold":property.Substring("q40Resistance".Length)+" resistance";
                        string unit=threshold?"":"%";
                        string multiplier=property=="q40Penalty"?"penaltyPercent":threshold?"thresholdPercent":"resistancePercent";
                        var allValues=values[spec].Where(p=>ItemSettings.GeneratedArmorKey(p.Key.Item2)).ToDictionary(p=>p.Key.Item2,p=>int.Parse(p.Value,CultureInfo.InvariantCulture),StringComparer.OrdinalIgnoreCase);
                        int inherited=(int)Math.Min(max,Math.Round(original*ItemSettings.ResolveGeneratedArmorPercent(allValues,group,multiplier)/100d,MidpointRounding.AwayFromZero));
                        Add(DirectRow(spec,new DirectField(new Field(key,label+" at reference Q40",0,max,"Sample-relative base value. Reset uses the "+multiplier.Replace("Percent","").ToLowerInvariant()+" multiplier; absent damage types stay absent."),inherited,original+unit,unit)),120);
                    }
                }
                scroll.AutoScrollPosition=Point.Empty;
                return;
            }
            if(ItemReferences.Items.Length==0)
            {
                Text("Item list not ready",34,true);
                Text("Choose Play with changes once to build the item list. After closing Underrail, select Reload settings.",58);
                return;
            }
            if(list.SelectedIndex<0){Text("No matching items. Try another search.",42);return;}
            var item=visible[list.SelectedIndex-generated.Length];librarySelection[view]=item.key;
            Text(item.name,37,true);
            Text(item.Category,28);
            Add(DirectRow(spec,item.WeightField),86);
            if(item.PriceEditable)Add(DirectRow(spec,item.PriceField),86);
            else if(!item.tradeEditable)Text("Trade value is protected by the game.",30);
            var armor=item.ArmorFields().ToArray();
            if(armor.Length>0){Text("Armor combat stats",38,true);foreach(var field in armor)Add(DirectRow(spec,field),86);}
            Text("Original game statistics",38,true);
            if(!item.PriceEditable&&item.baseValue is double basePrice)Text("Base item value: "+basePrice.ToString("0.##",CultureInfo.CurrentCulture),27);
            if(item.baseValue!=item.value)Text("Value per item: "+item.value.ToString("N0",CultureInfo.CurrentCulture),27);
            if(item.stackLimit>1)Text("Maximum stack: "+item.stackLimit.ToString("N0",CultureInfo.CurrentCulture),30);
            if(item.durability is >0)Text("Maximum durability: "+item.durability.Value.ToString("N0",CultureInfo.CurrentCulture),30);
            if(item.energy>0)Text("Energy capacity: "+item.energy.ToString("N0",CultureInfo.CurrentCulture),30);
            scroll.AutoScrollPosition=Point.Empty;
        }
        void Fill()
        {
            var query=search.Text.Trim();
            visible=pool.Where(i=>i.name.Contains(query,StringComparison.CurrentCultureIgnoreCase)||i.Category.Contains(query,StringComparison.CurrentCultureIgnoreCase)).ToArray();
            generated=armorView?ItemSettings.GeneratedArmorGroups.Where(g=>GroupLabel(g).Contains(query,StringComparison.CurrentCultureIgnoreCase)).ToArray():[];
            var prior=librarySelection.GetValueOrDefault(view);
            filling=true;list.BeginUpdate();
            try
            {
                list.Items.Clear();
                foreach(string group in generated)list.Items.Add(GroupLabel(group));
                foreach(var item in visible)
                {
                    string label=duplicateNames.Contains(item.name)?$"{item.name} ({item.Category}, value {item.value:N0}, weight {item.weight:0.00})":item.name;
                    list.Items.Add(label);
                }
                int groupIndex=Array.FindIndex(generated,g=>"generatedArmor."+g==prior);
                int index=Array.FindIndex(visible,i=>i.key==prior);
                list.SelectedIndex=groupIndex>=0?groupIndex:index>=0?index+generated.Length:list.Items.Count>0?0:-1;
            }
            finally{list.EndUpdate();filling=false;}
            Render();
        }
        list.SelectedIndexChanged+=(s,e)=>{if(!filling)Render();};
        search.TextChanged+=(s,e)=>Fill();
        search.Enabled=list.Enabled=armorView||ItemReferences.Items.Length>0;
        Fill();
    }
}
