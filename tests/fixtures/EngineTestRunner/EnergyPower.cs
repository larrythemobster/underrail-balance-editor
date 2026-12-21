using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        // Crafted energy pistols with attachment combinations: stored native cost, tooltip cost,
        // battery deduction of one shot, and live versus stored maximum energy.
        private static string EnergyPower()
        {
            var load=Map(0x06002f06,"f52076103604d3449ee9a0063df407c930b7d00594ebd01c32ed349ebeb593b4","zp","a");
            var craft=Map(0x060097d2,"0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164","cwp","a");
            var stored=Map(0x0600898D,"4182ce8095586bcd10565a7bb9bbb8787d8ae8018c0061e6bcae468b8ffe9ab3","bke","k");
            var consume=Map(0x0600885C,"1fe9d181579a978322373429774115af1eae9d09c07764d3ab1a21c0f0291d5e","eub","a");
            var tip=Map(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g");
            var definition=T("coh").GetProperty("Definition");
            var battery=T("coh").GetProperty("Battery");
            var paths=new Dictionary<string,string>{
                {"SmartModule","Weapons\\SmartModule"},{"CircularWaveAmplifier","Devices\\CircularWaveAmplifier"},
                {"HighEfficiencyEnergyConverter","Devices\\HighEfficiencyEnergyConverter"},{"Polarizer","Weapons\\xpbl\\Polarizer"}};
            var combos=new[]{new string[0],new[]{"SmartModule"},new[]{"CircularWaveAmplifier"},new[]{"HighEfficiencyEnergyConverter"},new[]{"Polarizer"},
                new[]{"CircularWaveAmplifier","HighEfficiencyEnergyConverter"},new[]{"SmartModule","Polarizer"}};
            var rows=new List<object>();
            object Load(string key,int quality)
            {
                var item=load.Invoke(null,new object[]{key});
                if(item==null)throw new InvalidOperationException("Missing "+key);
                T("fv").GetProperty("QualityLevel").SetValue(item,quality,null);
                return item;
            }
            foreach(string emitter in new[]{"LaserEmitter","PlasmaDischarger","ElectroshockGenerator"})
            foreach(int quality in new[]{40,110})
            foreach(var parts in combos)
            {
                var recipe=Activator.CreateInstance(T("cfm"));
                var slots=(IDictionary)T("cwp").GetProperty("Slots").GetValue(recipe,null);
                var input=(IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string),T("coh")));
                foreach(string key in slots.Keys)input.Add(key,null);
                input["frame"]=Load("Weapons\\EnergyPistolFrame",quality);
                input["projector"]=Load("Weapons\\"+emitter,quality);
                input["energyCore"]=Load("EnergyCores\\PlasmaCore",quality);
                for(int n=0;n<parts.Length;n++)input["enhancement"+(n+1)]=Load(paths[parts[n]],40);
                var result=craft.Invoke(recipe,new[]{null,input});
                if(!(bool)T("cfe").GetField("d").GetValue(result))throw new InvalidOperationException("Native recipe failed "+emitter+" "+string.Join("/",parts));
                var weapon=M(T("cfe"),"a").Invoke(result,null);
                var def=definition.GetValue(weapon,null);
                var body=Activator.CreateInstance(T("ecs"));tip.Invoke(null,new[]{body,weapon,null});
                var tooltip=(string)M(T("ecs"),"a").Invoke(body,null);
                var shown=Regex.Match(tooltip,@"Energy usage per shot:\s*([0-9.]+)");
                int max=(int)T("coh").GetProperty("MaxBattery").GetValue(weapon,null);
                battery.SetValue(weapon,(double)max,null);
                bool fired=(bool)consume.Invoke(null,new[]{null,weapon});
                double used=max-(double)battery.GetValue(weapon,null);
                rows.Add(new{emitter,quality,parts,visual=M(T("bk3"),"a3").Invoke(def,null),stored=stored.Invoke(def,null),
                    tooltip=shown.Success?double.Parse(shown.Groups[1].Value,CultureInfo.InvariantCulture):-1,fired,used,max,storedMax=M(T("bk3"),"ba").Invoke(def,null)});
            }
            return Json(new{ok=true,suite="energy-power",rows});
        }
    }
}
