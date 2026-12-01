using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Linq;
using HarmonyLib;
using BepInEx;
using BepInEx.NET.Common;

namespace UnderrailBalance.Plugin
{
    [BepInPlugin("underrailbalance.armor","Underrail Balance: Armor","0.1.0")]
    public sealed class ArmorPlugin:BasePlugin
    {
        private static NativeArmorStats stats;
        private static Dictionary<string,int> rules;
        private static MethodInfo provider,visual;
        private static FieldInfo quest;
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type,FieldInfo> paths=new System.Collections.Concurrent.ConcurrentDictionary<Type,FieldInfo>();
        private static MethodInfo aggregate,tooltipDefense,tooltipPenalty;
        private static readonly HashSet<MethodBase> specialDefense=new HashSet<MethodBase>();
        public override void Load()
        {
            var patched=new List<MethodInfo>();
            try
            {
                string path=Path.Combine(Paths.ConfigPath,ItemSettings.FileName);
                if(!File.Exists(path))return;
                using(var stream=File.OpenRead(path))rules=ItemSettings.ReadArmor(stream);
                if(rules.Count==0)return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                stats=new NativeArmorStats(module);
                provider=SteamBuild.Verify(module,0x060000C2,"1b921c0466887e4d1e3e6262b5996f7a950ffd95a276e8b76ff4d75ba60ccc10") as MethodInfo;
                quest=module.Assembly.GetType("bk3",true).GetField("v");
                visual=SteamBuild.Verify(module,0x060089DE,"f2c628b39c5cbf77aac3565ff7a6980da3f8bf421b1b1fbb49bcd7c91ecee85f") as MethodInfo;
                if(visual==null||visual.DeclaringType.FullName!="bk3"||visual.Name!="a3"||visual.IsStatic||visual.ReturnType!=typeof(string)||visual.GetParameters().Length!=0)
                    throw new InvalidDataException("Unexpected armor visual mapping.");
                aggregate=Map(module,0x06009C6A,"fc560d7d33d1ff1fc070639575abe074a6787dfb3a9f7f81f8c7433cf19d4cc1","nw","a",false,"cgk");
                tooltipDefense=Map(module,0x0600BEE8,"e4978b0f126258d2d904b4245293fa90b47048541f8fb925417400cd52ad2ac0","cq4","e",true,"ecs","coh");
                tooltipPenalty=Map(module,0x0600BEE9,"17981c57b1c4ce90e3b77344bafdc97a8ff4386783016bb887f0ab4bbd2467c8","cq4","l",true,"ecs","coh","efk");
                specialDefense.Clear();
                var dictionary=typeof(Dictionary<,>).MakeGenericType(stats.DamageType.ReturnType,stats.Range);
                foreach(var site in new[]{
                    new {Token=0x06009717,Hash="8c05e1c0353fcb5d101e46a9bf68fa8440fa17739a0ab5ef4a667f5941cbdb32",Type="d8j"},
                    new {Token=0x06009734,Hash="be14516da76c5eacead9da321cf44e4466faa04e809b5af9b46ee7088e1e2173",Type="ctt"},
                    new {Token=0x0600978C,Hash="b69118cda5945f273483675769f73b2d9e426f88ca5a1028ab7fbfd58010383a",Type="dwb"},
                    new {Token=0x06009798,Hash="33811d633ecbc28c52297294ad4bc15546cb1cd3dd92101fd4d296147c6b09be",Type="eey"}})
                {
                    var method=SteamBuild.Verify(module,site.Token,site.Hash) as MethodInfo;
                    if(method==null||method.DeclaringType.FullName!=site.Type||method.Name!="ah7"||method.IsStatic||method.ReturnType!=typeof(void)||
                        !method.GetParameters().Select(p=>p.ParameterType).SequenceEqual(new[]{dictionary,module.Assembly.GetType("cwt",true),module.Assembly.GetType("cgk",true),module.Assembly.GetType("efk",true)}))
                        throw new InvalidDataException("Unexpected special armor defense mapping.");
                    specialDefense.Add(method);
                }
                foreach(var m in new[]{aggregate,tooltipDefense,tooltipPenalty}.Concat(specialDefense.Cast<MethodInfo>()))
                {
                    patched.Add(m);
                    HarmonyInstance.Patch(m,transpiler:new HarmonyMethod(typeof(ArmorPlugin).GetMethod(nameof(Rewrite),BindingFlags.Static|BindingFlags.NonPublic)));
                }
                Log.LogInfo("Armor rules loaded: "+rules.Count);
            }
            catch(Exception e)
            {
                foreach(var m in patched)HarmonyInstance.Unpatch(m,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Armor rules not applied: "+e);
            }
        }
        private static MethodInfo Map(Module module,int token,string hash,string type,string name,bool isStatic,params string[] args)
        {
            var m=SteamBuild.Verify(module,token,hash) as MethodInfo;
            if(m==null||m.DeclaringType.FullName!=type||m.Name!=name||m.IsStatic!=isStatic||m.ReturnType!=typeof(void)||!m.GetParameters().Select(p=>p.ParameterType.FullName).SequenceEqual(args))
                throw new InvalidDataException("Unexpected armor read mapping.");
            return m;
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            var code=new List<CodeInstruction>();int resistances=0,penalty=0;
            var r=typeof(ArmorPlugin).GetMethod(nameof(ReadResistance),BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(stats.Resistances.ReturnType);
            var p=typeof(ArmorPlugin).GetMethod(nameof(ReadPenalty),BindingFlags.Static|BindingFlags.NonPublic);
            foreach(var i in instructions)
            {
                if(i.opcode==OpCodes.Callvirt&&(Equals(i.operand,stats.Resistances)||Equals(i.operand,stats.Penalty)))
                {
                    bool resistance=Equals(i.operand,stats.Resistances);
                    var load=new CodeInstruction(specialDefense.Contains(__originalMethod)?OpCodes.Ldarg_3:OpCodes.Ldarg_1);
                    load.labels.AddRange(i.labels);i.labels.Clear();
                    load.blocks.AddRange(i.blocks);i.blocks.Clear();
                    code.Add(load);
                    i.opcode=OpCodes.Call;i.operand=resistance?r:p;
                    if(resistance)resistances++;else penalty++;
                }
                code.Add(i);
            }
            if(resistances!=(__originalMethod==aggregate?2:__originalMethod==tooltipDefense?3:specialDefense.Contains(__originalMethod)?1:0)||penalty!=( __originalMethod==aggregate?1:__originalMethod==tooltipPenalty?2:0))
                throw new InvalidDataException("Unexpected armor read count.");
            return code;
        }
        private static string Identity(object definition,object item)
        {
            if(definition==null||item==null||(bool)quest.GetValue(definition))return null;
            var source=provider.Invoke(item,null);
            if(source==null)return null;
            var t=source.GetType();
            if(!t.IsGenericType)return null;
            string providerName=t.GetGenericTypeDefinition().FullName;
            if(providerName=="TimelapseVertigo.Rules.Items.IndependentItemDefinitionProvider`1")
            {
                if(t.GetGenericArguments()[0]!=definition.GetType())return null;
                // Exact native armor definition types: body, head, footwear.
                string slot;
                switch(definition.GetType().FullName)
                {
                    case "c43":slot="body";break;
                    case "bqu":slot="head";break;
                    case "c5s":slot="feet";break;
                    default:return null;
                }
                return "generatedArmor."+ItemSettings.GeneratedArmorGroup(slot,(string)visual.Invoke(definition,null))+".";
            }
            if(providerName!="TimelapseVertigo.Rules.Items.LibraryItemDefinitionProvider`1")return null;
            var field=paths.GetOrAdd(t,x=>x.GetField("a",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly));
            string key=(string)field.GetValue(source);
            return ItemSettings.IsLibraryPath(key)&&key.StartsWith("armor\\",StringComparison.OrdinalIgnoreCase)?"item."+key+".":null;
        }
        private static bool Generated(string id)=>id!=null&&id.StartsWith("generatedArmor.",StringComparison.Ordinal);
        private static double ScaleFactor(string id,string target,string multiplier)
        {
            string group=id.Substring("generatedArmor.".Length,id.Length-"generatedArmor.".Length-1);
            return ItemSettings.ResolveArmorFactor(rules,group,target,multiplier);
        }
        private static double ReadPenalty(object definition,object item)
        {
            var id=Identity(definition,item);
            double native=(double)stats.Penalty.Invoke(definition,null);
            if(Generated(id))
            {
                double factor=ScaleFactor(id,"q40Penalty","penaltyPercent");
                return factor==1?native:Math.Min(1,native*factor);
            }
            if(id!=null&&rules.TryGetValue(id+"armorPenalty",out int value))return value*.01;
            return native;
        }
        private static T ReadResistance<T>(object definition,object item) where T:class
        {
            var original=(T)stats.Resistances.Invoke(definition,null);
            var id=Identity(definition,item);
            if(id==null||!(original is IList native))return original;
            bool generated=Generated(id);
            // A Q40 target overrides the inherited multiplier for its damage type only.
            var list=(IList)Activator.CreateInstance(typeof(T));bool changed=false;
            foreach(var range in native)
            {
                var type=stats.DamageType.Invoke(range,null);
                int threshold=(int)stats.Threshold.Invoke(range,null);
                double resistance=(double)stats.Resistance.Invoke(range,null);
                if(generated)
                {
                    double thresholdFactor=ScaleFactor(id,"q40Threshold"+type,"thresholdPercent");
                    double resistanceFactor=ScaleFactor(id,"q40Resistance"+type,"resistancePercent");
                    if(thresholdFactor!=1){threshold=(int)Math.Min(int.MaxValue,Math.Round(threshold*thresholdFactor,MidpointRounding.AwayFromZero));changed=true;}
                    if(resistanceFactor!=1){resistance=Math.Min(1,resistance*resistanceFactor);changed=true;}
                }
                else
                {
                    if(rules.TryGetValue(id+"threshold"+type,out int t)){threshold=t;changed=true;}
                    if(rules.TryGetValue(id+"resistance"+type,out int r)){resistance=r*.01;changed=true;}
                }
                list.Add(stats.Constructor.Invoke(new[]{type,(object)threshold,resistance}));
            }
            return changed?(T)list:original;
        }
    }
}
