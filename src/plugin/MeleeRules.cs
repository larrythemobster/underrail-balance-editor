using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace UnderrailBalance.Plugin
{
    // Shares the reviewed normal-attack and tooltip read hooks with firearm rules.
    internal sealed class MeleeRules
    {
        internal static readonly Dictionary<string,string[]> Families=new Dictionary<string,string[]>(StringComparer.Ordinal)
        {
            {"knife",new[]{"Knife","Dagger","SerratedKnife"}},
            {"blunt",new[]{"Crowbar","Sledgehammer"}},
            {"glove",new[]{"Glove_Leather","Glove_Metal","Glove_Boxing"}},
            {"spear",new[]{"Spear"}},
            {"sword",new[]{"Sword","Machete_Straight","Machete_Curved"}}
        };
        internal static bool IsCrafted(string section)
        {
            if(!CraftedSelector.Valid(section))return false;
            var subtype=section.Substring(8,section.IndexOf('@')-8);
            return IsMeleeSubtype(subtype);
        }
        internal static bool IsMeleeSubtype(string subtype)
        {
            foreach(var family in Families.Values)if(Array.IndexOf(family,subtype)>=0)return true;
            return false;
        }
        private readonly Dictionary<string,PistolSettings> sections=new Dictionary<string,PistolSettings>(StringComparer.Ordinal);
        internal static MeleeRules Read(Stream stream)
        {
            if(stream.Length>32768)throw new InvalidDataException("Melee profile exceeds 32768 bytes.");
            var profile=new MeleeRules();
            var allowed=new HashSet<string>(StringComparer.Ordinal);
            foreach(var family in Families)
            {
                allowed.Add("category:"+family.Key);
                foreach(var subtype in family.Value)allowed.Add("subtype:"+subtype);
            }
            bool schema=false;
            string section=null;
            int? damage=null,ap=null,min=null,max=null;
            Action finish=()=>{
                if(section==null)return;
                if(min.HasValue&&max.HasValue&&min.Value>max.Value)throw new InvalidDataException("Minimum damage exceeds maximum: "+section);
                if(profile.sections.ContainsKey(section) || (!damage.HasValue && !ap.HasValue && !min.HasValue && !max.HasValue))
                    throw new InvalidDataException("Duplicate or empty melee selector: "+section);
                profile.sections.Add(section,new PistolSettings(damage,ap,damageMin:min,damageMax:max));
            };
            using(var reader=new StreamReader(stream))
            {
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    line=line.Trim();
                    if(line.Length==0 || line[0]=='#')continue;
                    if(!schema)
                    {
                        if(line!="schemaVersion=1")throw new InvalidDataException("Expected melee schemaVersion=1.");
                        schema=true;continue;
                    }
                    if(line[0]=='[' && line[line.Length-1]==']')
                    {
                        finish();
                        section=line.Substring(1,line.Length-2);
                        if(!allowed.Contains(section) && !NamedSelector.Valid(section) && !IsCrafted(section))throw new InvalidDataException("Unsupported melee selector: "+section);
                        damage=ap=min=max=null;continue;
                    }
                    int pos=line.IndexOf('='),value;
                    if(section==null || pos<1 || !int.TryParse(line.Substring(pos+1).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out value))
                        throw new InvalidDataException("Expected integer in melee section.");
                    switch(line.Substring(0,pos).Trim())
                    {
                        case "damageMin" when !min.HasValue && value>=0 && value<=1000 && FirearmRules.Individual(section):min=value;break;
                        case "damageMax" when !max.HasValue && value>=0 && value<=1000 && FirearmRules.Individual(section):max=value;break;
                        case "damagePercent" when !damage.HasValue && value>=25 && value<=300:damage=value;break;
                        case "baseAttackAp" when !ap.HasValue && value>=1 && value<=50:ap=value;break;
                        default:throw new InvalidDataException("Invalid or duplicate melee setting: "+line);
                    }
                }
            }
            if(!schema)throw new InvalidDataException("Missing melee schema.");
            finish();return profile;
        }
        internal bool HasNamed {get {foreach(var key in sections.Keys)if(key.StartsWith("weapon:",StringComparison.Ordinal)||key.StartsWith("crafted:",StringComparison.Ordinal))return true;return false;}}
        internal PistolSettings ResolveNamed(object subtype,string id,string visual,PistolSettings fallback)
        {
            if(subtype==null)return fallback;
            if(string.IsNullOrEmpty(id)){var crafted=CraftedSelector.Key(subtype.ToString(),visual);return crafted!=null && IsCrafted(crafted) && sections.TryGetValue(crafted,out var exact)?PistolSettings.Merge(exact,fallback):fallback;}
            foreach(var family in Families.Values)if(Array.IndexOf(family,subtype.ToString())>=0 && sections.TryGetValue(NamedSelector.Key(id,visual),out var rule))return PistolSettings.Merge(rule,fallback);
            return fallback;
        }
#if !NET10_0_OR_GREATER
        internal void BindDamageReferences(string catalogPath)
        {
            CraftedDamageReferences.Bind(sections,catalogPath);
        }
#endif
        internal Dictionary<object,PistolSettings> Bind(Type enumType)
        {
            var result=new Dictionary<object,PistolSettings>();
            foreach(var family in Families)
            {
                sections.TryGetValue("category:"+family.Key,out var common);
                foreach(var subtype in family.Value)
                {
                    sections.TryGetValue("subtype:"+subtype,out var specific);
                    var merged=PistolSettings.Merge(specific,common);
                    if(!merged.Any)continue;
                    if(!Enum.IsDefined(enumType,subtype))throw new InvalidDataException("Missing mapped melee subtype: "+subtype);
                    result.Add(Enum.Parse(enumType,subtype),merged);
                }
            }
            return result;
        }
    }
}
