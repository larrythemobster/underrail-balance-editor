using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
namespace UnderrailBalance.Plugin
{
    internal static class PsiRules
    {
        internal sealed class Rule
        {
            internal readonly string Id,CooldownKey;
            internal readonly int? AP,Psi,Cooldown;
            internal Rule(string id,int? ap,int? psi,int? cooldown,string cooldownKey){Id=id;AP=ap;Psi=psi;Cooldown=cooldown;CooldownKey=cooldownKey;}
            internal int? Original(string field)=>field=="ap"?AP:field=="cost"?Psi:field=="cooldown"?Cooldown:DamageOriginal(Id,field);
        }
        internal static readonly Rule[] Rules={
            new Rule("e7j",15,30,8,"Psi.CryogenicBarrier"),
            new Rule("bnw",20,80,5,"Psi.MotorCognitiveTransference"),
            new Rule("dfd",15,50,6,"Psi.PsychosomaticPredation"),
            new Rule("evz",25,70,null,null),
            new Rule("bfk",15,20,8,"Psi.TelekineticGrounding"),
            new Rule("ari",10,25,12,"Psi.PsychokineticChain"),
            new Rule("c2q",25,50,3,"Psi.EmpBlast"),
            new Rule("a9y",null,null,2,"Psi.Precognition"),
            new Rule("dlj",15,40,10,"Stasis"),
            new Rule("eqr",20,40,6,"TemporaryRewind"),
            new Rule("e6g",5,35,3,"LimitedTemporalIncrement"),
            new Rule("c0o",0,50,6,"PsychotemporalContraction"),
            new Rule("c4n",10,25,4,"PsychotemporalDilation"),
            new Rule("e6s",10,15,5,"EntropicRecurrence"),
            new Rule("ed3",20,15,null,null),
            new Rule("a9",25,20,10,"Psi.CryoShield"),
            new Rule("eod",25,40,12,"Psi.ExothermicAura"),
            new Rule("d7l",35,50,3,"Psi.CryokineticOrb"),
            new Rule("ezt",10,10,4,"Psi.DisruptiveField"),
            new Rule("byu",30,50,5,"Psi.Implosion"),
            new Rule("ehf",10,15,3,"Psi.ElectrokineticImprint"),
            new Rule("ati",10,40,10,"Psi.NeurovisualDisruption"),
            new Rule("d97",30,25,8,"Psi.PseudoSpatialProjection"),
            new Rule("px",20,25,5,"Psi.PsiCognitiveInterruption"),
            new Rule("eq6",35,60,10,"Psi.Bilocation"),
            new Rule("g7",35,50,8,"Psi.Enrage"),
            new Rule("aph",10,30,5,"Psi.ThermodynamicDestabilization"),
            new Rule("ci5",10,15,1,"Psi.TelekineticProxy"),
            new Rule("be7",10,60,8,"Psi.MentalBreakdown"),
            new Rule("dl3",30,35,null,null),
            new Rule("c5y",20,25,null,null),
            new Rule("e5o",null,null,null,null),
            new Rule("dx2",15,40,8,"Psi.Frighten"),
            new Rule("cp5",15,40,8,"Psi.Forcefield"),
            new Rule("dzs",18,15,null,null),
            new Rule("cmp",10,65,8,"Psi.Cryostasis"),
            new Rule("dxh",15,50,3,"Psi.TelekineticPunch"),
            new Rule("h7",25,15,null,null),
            new Rule("c67",35,40,3,"Psi.Pyrokinesis"),
        };
        internal sealed class DamageRange
        {
            internal readonly string Id,Prefix,Label;
            internal readonly int Low,High;
            internal readonly double LowScale,HighScale;
            internal DamageRange(string id,string prefix,string label,int low,int high,double ls,double hs)
            {Id=id;Prefix=prefix;Label=label;Low=low;High=high;LowScale=ls;HighScale=hs;}
        }
        internal static readonly DamageRange[] DamageRanges={
            new DamageRange("dzs","damage","Damage",10,11,.2,.4),
            new DamageRange("dxh","damage","Mechanical damage",9,10,.4,.65),
            new DamageRange("h7","cold","Cold damage",8,9,.2,.38),
            new DamageRange("h7","mechanical","Mechanical damage",6,7,.15,.25),
            new DamageRange("c67","damage","Heat damage",20,21,.4,.85),
            new DamageRange("c5y","damage","Heat damage per pulse",5,6,.1,.2)
        };
        internal static int? DamageOriginal(string id,string field)
        {
            foreach(var r in DamageRanges)if(r.Id==id)
            {
                if(field==r.Prefix+"Min")return r.Low;
                if(field==r.Prefix+"Max")return r.High;
            }
            return null;
        }
        internal static int Value(Dictionary<string,int> values,DamageRange r,bool upper)
        {
            return values.TryGetValue("psi."+r.Id+"."+r.Prefix+(upper?"Max":"Min"),out int value)?value:upper?r.High:r.Low;
        }
        internal static bool Field(string key,out Rule rule,out string field,out int min,out int max)
        {
            var parts=key.Split('.');
            rule=parts.Length==3&&parts[0]=="psi"?Array.Find(Rules,r=>r.Id==parts[1]):null;
            field=parts.Length==3?parts[2]:"";
            min=0;max=field=="ap"?100:field=="cost"?200:field=="cooldown"?30:500;
            return rule!=null&&rule.Original(field).HasValue;
        }
        internal static Dictionary<string,int> Read(Stream stream)
        {
            if(stream.Length>32768)throw new InvalidDataException("Psi settings are too large.");
            var result=new Dictionary<string,int>(StringComparer.Ordinal);bool schema=false;
            using(var reader=new StreamReader(stream))
            {
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    line=line.Trim();if(line.Length==0||line[0]=='#')continue;
                    if(!schema){if(line!="schemaVersion=1")throw new InvalidDataException("Invalid psi settings version.");schema=true;continue;}
                    int eq=line.IndexOf('=');if(eq<1)throw new InvalidDataException("Invalid psi setting.");
                    var key=line.Substring(0,eq).Trim();
                    if(!Field(key,out var r,out var field,out int min,out int max)||!int.TryParse(line.Substring(eq+1).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out int n)||n<min||n>max||result.ContainsKey(key))
                        throw new InvalidDataException("Invalid or duplicate psi setting: "+key);
                    result.Add(key,n);
                }
            }
            if(!schema)throw new InvalidDataException("Missing psi settings version.");
            foreach(var r in DamageRanges)if(Value(result,r,false)>Value(result,r,true))throw new InvalidDataException("Minimum psi damage cannot exceed maximum damage. Adjust both bounds if necessary.");
            return result;
        }
    }
}
