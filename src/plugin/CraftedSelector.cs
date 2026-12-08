using System;
using System.Text.RegularExpressions;
namespace UnderrailBalance.Plugin
{
    internal static class CraftedSelector
    {
        internal static string Key(string subtype,string visual)
        {
            if(string.IsNullOrEmpty(visual)||visual.Length>120)return null;
            string pattern=null;
            switch(subtype)
            {
                case "Crossbow":pattern=@"\Acrossbow\.[1-5](?=\.|\z)";break;
                case "Shotgun_Regular":pattern=@"\Ashotgun\.[1-3]\.[12](?=\.|\z)";break;
                case "Shotgun_Combat":pattern=@"\AcombatShotgun\.[1-3]\.[12](?=\.|\z)";break;
                case "Pistol_Laser":pattern=@"\AenergyPistol\.1\.1(?=\.)";break;
                case "Pistol_Plasma":pattern=@"\AenergyPistol\.1\.2(?=\.)";break;
                case "Pistol_Electro":pattern=@"\AenergyPistol\.1\.3(?=\.)";break;
                case "Pistol_Acid_Blob":pattern=@"\AchemicalPistol\.1\.1(?=\.)";break;
                case "Pistol_Cryo_Blob":pattern=@"\AchemicalPistol\.1\.2(?=\.)";break;
                case "Pistol_Indendiary_Blob":pattern=@"\AchemicalPistol\.1\.3(?=\.)";break;
                case "LMG_9":pattern=@"\Almg\.(tango|grudge|ratchet|guardian)\.[0-9]+\.9(?=\.|\z)";break;
                case "LMG_44":pattern=@"\Almg\.(tango|grudge|ratchet|guardian)\.[0-9]+\.44(?=\.|\z)";break;
                case "Minigun_44":pattern=@"\Aminigun\.(barbarian|destroyer)\.[0-9]+(?=\.)";break;
                case "Minigun_127":pattern=@"\Aminigun\.(predator|terminator)\.[0-9]+(?=\.)";break;
                case "GrenadeLauncher_25":pattern=@"\AgrenadeLauncher\.(petard|tsar)\.[0-9]+\.(short|long)(?=\.|\z)";break;
                case "GrenadeLauncher_40":pattern=@"\AgrenadeLauncher\.(mangonel|onager)\.[0-9]+\.(short|long)(?=\.|\z)";break;
                case "RocketLauncher_84":pattern=@"\ArocketLauncher\.(sting|stormbolt|scepter|beamer|maul)\.[0-2](?=\.|\z)";break;
                case "Knife":pattern=@"\Aknife\.[1-4]\.1(?:\.m[01])?\z";break;
                case "Dagger":pattern=@"\Aknife\.[1-4]\.2(?:\.m[01])?\z";break;
                case "SerratedKnife":pattern=@"\Aknife\.[1-4]\.3(?:\.m[01])?\z";break;
                case "Sledgehammer":pattern=@"\Asledgehammer\.[1-9](?=\.|\z)";break;
            }
            if(pattern==null)return null;
            var match=Regex.Match(visual,pattern);
            if(!match.Success)return null;
            var parts=match.Value.Split('.');
            string key=match.Value;
            if(parts[0]=="lmg")key=parts[0]+"."+parts[1]+"."+parts[3];
            if(parts[0]=="minigun"||parts[0]=="rocketLauncher")key=parts[0]+"."+parts[1];
            if(parts[0]=="grenadeLauncher")key=parts[0]+"."+parts[1]+"."+parts[3];
            return "crafted:"+subtype+"@"+key;
        }
        internal static bool Valid(string section)
        {
            if(!section.StartsWith("crafted:",StringComparison.Ordinal))return false;
            var parts=section.Substring(8).Split('@');
            if(parts.Length!=2)return false;
            string key=parts[1];
            var p=key.Split('.');
            string visual=key;
            switch(p[0])
            {
                case "energyPistol":case "chemicalPistol":visual=key+".1";break;
                case "lmg":if(p.Length!=3)return false;visual=p[0]+"."+p[1]+".0."+p[2];break;
                case "minigun":visual=key+".0.jump1";break;
                case "rocketLauncher":visual=key+".0";break;
                case "grenadeLauncher":if(p.Length!=3)return false;visual=p[0]+"."+p[1]+".0."+p[2];break;
            }
            return Key(parts[0],visual)==section;
        }
    }
}
