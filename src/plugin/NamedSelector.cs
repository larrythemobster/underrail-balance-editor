using System;
using System.Text.RegularExpressions;
namespace UnderrailBalance.Plugin
{
    internal static class NamedSelector
    {
        internal static string Key(string id,string visual)=>"weapon:"+id+"@"+(visual??"");
        internal const string DisposableLauncher="weapon:@xphw_Weapons.240";
        internal static bool Valid(string section)=>section==DisposableLauncher || Regex.IsMatch(section,@"\Aweapon:[A-Za-z0-9_.-]{1,100}@[A-Za-z0-9_.-]{0,100}\z");
    }
}
