using UnderrailBalance.Plugin;
namespace UnderrailBalance.Editor;
internal sealed partial class EditorForm
{
    private void ShowGameplay(PanelSpec spec)
    {
        var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(0)};
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute,46));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,54));outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        outer.Controls.Add(new Label{Text="Gameplay",Font=new Font("Segoe UI Semibold",22),Dock=DockStyle.Fill},0,0);
        outer.Controls.Add(new Label{Text="Adjust difficulty, target defenses, ammunition penetration, generated item quality, attachments, device power, world content, random encounters, enemy respawns, fishing and taser settings. Changes apply after restarting the game. World content requires a new campaign.",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,1);
        var scroll=new Panel{AutoScroll=true,Dock=DockStyle.Fill};
        var rows=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=1,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(0,0,16,0)};
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        rows.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
        rows.Controls.Add(new Label{Text="Difficulty (independent overrides)",Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill},0,rows.RowCount++);
        foreach(var rule in FishingSettings.Rules.OrderBy(r=>r.Key.StartsWith("difficulty",StringComparison.Ordinal)?-4:r.Key.StartsWith("enemy",StringComparison.Ordinal)?-3:r.Key.StartsWith("generatedQuality",StringComparison.Ordinal)?-2:(r.Key.StartsWith("attachment",StringComparison.Ordinal)||r.Key.StartsWith("sightCompatibility",StringComparison.Ordinal)||r.Key.StartsWith("weaponRetrofit",StringComparison.Ordinal))?-1:r.Key=="disableTimedRespawns"?3:r.Key=="expandedWorldContent"||r.Key=="randomEncounterMinimumChancePercent"?2:r.Key.StartsWith("fishing",StringComparison.Ordinal)?1:0))
        {
            if(rule.Key=="enemyMechanicalResistancePercent")
            {
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
                rows.Controls.Add(new Label{Text="Target mechanical defenses (player attacks only)",Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill},0,rows.RowCount++);
            }
            if(rule.Key=="enemyPenetration5Percent")
            {
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
                rows.Controls.Add(new Label{Text="Additional ammunition armor penetration (player attacks only)",Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill},0,rows.RowCount++);
            }
            if(rule.Key=="generatedQualityPercent")
            {
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
                rows.Controls.Add(new Label{Text="Randomly generated item quality (experimental)",Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill},0,rows.RowCount++);
            }
            if(rule.Key=="weaponRetrofitEnabled")
            {
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
                rows.Controls.Add(new Label{Text="Weapon attachments and retrofitting",Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill},0,rows.RowCount++);
            }
            if(rule.Key=="deviceLanternEnergyPercent")
            {
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
                rows.Controls.Add(new Label{Text="Battery-powered devices",Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill},0,rows.RowCount++);
            }
            if(rule.Key=="taserAp")
            {
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
                rows.Controls.Add(new Label{Text="Taser (combat utility)",Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill},0,rows.RowCount++);
            }
            if(rule.Key=="randomEncounterMinimumChancePercent")
            {
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
                rows.Controls.Add(new Label{Text="Random encounters",Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill},0,rows.RowCount++);
            }
            if(rule.Key=="fishingWaitSeconds")
            {
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
                rows.Controls.Add(new Label{Text="Fishing",Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill},0,rows.RowCount++);
            }
            if(rule.Key=="expandedWorldContent"||rule.Key=="disableTimedRespawns")
            {
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
                rows.Controls.Add(new Label{Text=rule.Key=="expandedWorldContent"?"World content (new campaign only)":"Enemy respawning",Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill},0,rows.RowCount++);
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute,150));
                rows.Controls.Add(DirectRow(spec,new DirectField(spec.Fields.Single(f=>f.Key==rule.Key),0,"0 (original)","")),0,rows.RowCount++);
                continue;
            }
            string unit=(rule.Key=="sightCompatibilityExpanded"||rule.Key=="weaponRetrofitEnabled")?"":rule.Key.StartsWith("fishing")?"seconds":rule.Key.EndsWith("Percent")?"%":rule.Key.StartsWith("generatedQuality",StringComparison.Ordinal)?"quality":rule.Key=="difficultyDominatingUncapped"?"":rule.Key=="attachmentAnatomicalPrecisionBonus"||rule.Key=="attachmentDigitalPrecisionBonus"?"percentage points":rule.Key=="attachmentMuzzleRounds"?"rounds":rule.Key=="taserAp"?"AP":"turns";
            rows.RowStyles.Add(new RowStyle(SizeType.Absolute,rule.Key=="randomEncounterMinimumChancePercent"?150:120));
            rows.Controls.Add(DirectRow(spec,new DirectField(spec.Fields.Single(f=>f.Key==rule.Key),rule.Original,(rule.Key=="difficultyNpcHealthPercent"?"100% Normal / 200% DOMINATING":rule.Key=="difficultyBossHealthPercent"?"100% Normal / 400% DOMINATING":rule.Key=="generatedQualityMax"?"Default Q300 when active":rule.Key=="randomEncounterMinimumChancePercent"?"0% (native chances)":rule.Original+" "+unit),unit)),0,rows.RowCount++);
        }
        scroll.Controls.Add(rows);outer.Controls.Add(scroll,0,2);page.Controls.Add(outer);page.Enabled=store!=null;
    }
}
