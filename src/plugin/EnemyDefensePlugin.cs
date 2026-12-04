using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    // Attack-local modifiers. Never mutate the shared native ammunition context,
    // the target's equipment, innate defenses, immunity flags, or saved data.
    [BepInPlugin("underrailbalance.enemydefense","Underrail Balance: Enemy mechanical defenses","0.1.0")]
    public sealed class EnemyDefensePlugin : BasePlugin
    {
        private const BindingFlags Instance=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        private static Dictionary<string,int> rules;
        private static MethodInfo nativeContext,owner,actorId,service,world,player;
        private static FieldInfo source,sourceId,ammo,threshold,resistance;
        private static object mechanical;
        private static readonly MethodInfo Clone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.Instance|BindingFlags.NonPublic);
        public override void Load()
        {
            MethodInfo attack=null;
            try
            {
                var path=Path.Combine(Paths.ConfigPath,FishingSettings.FileName);
                if(!File.Exists(path))return;
                using(var file=File.OpenRead(path))rules=FishingSettings.ReadFor(file,"enemy");
                if(!rules.Any(k=>k.Key.StartsWith("enemyPenetration",StringComparison.Ordinal)?k.Value!=0:k.Value!=100))return;
                var module=SteamBuild.Resolve(Paths.ExecutablePath).GetDamage.Module;
                var a=module.Assembly;var context=a.GetType("cn5",true);var hit=a.GetType("cwt",true);
                attack=(MethodInfo)SteamBuild.Verify(module,0x06009C59,"c1f2968e599977019ec88f2331f1c4ad588a1a9f73a2a13c0dff13e027bfafc8");
                nativeContext=(MethodInfo)SteamBuild.Verify(module,0x06009BED,"06cf362b8b3f71bbed747873e535d6065d1040440dfddc82b3bdd408b9837a29");
                owner=a.GetType("dzz",true).GetMethod("a1",Instance,null,Type.EmptyTypes,null);
                actorId=a.GetType("efk",true).GetMethod("be",Instance,null,Type.EmptyTypes,null);
                var worldService=a.GetType("cnk",true);
                service=a.GetType("bpo",true).GetMethods(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).Single(m=>m.Name=="GetService"&&m.IsGenericMethodDefinition&&m.GetParameters().Length==0).MakeGenericMethod(worldService);
                world=worldService.GetMethod("aqu",Type.EmptyTypes);
                player=a.GetType("cyt",true).GetMethod("v",Instance,null,Type.EmptyTypes,null);
                source=hit.GetField("i",Instance);sourceId=source.FieldType.GetField("d",Instance);ammo=hit.GetField("x",Instance);
                threshold=context.GetField("c",Instance);resistance=context.GetField("d",Instance);
                mechanical=Enum.Parse(threshold.FieldType.GetGenericArguments()[0],"Mechanical");
                if(attack.DeclaringType.FullName!="nw"||attack.GetParameters().Length!=1||attack.GetParameters()[0].ParameterType!=hit||nativeContext.ReturnType!=context||actorId.ReturnType!=typeof(Guid)||sourceId.FieldType!=typeof(Guid)||threshold.FieldType!=resistance.FieldType)
                    throw new InvalidDataException("Unexpected attack context mapping.");
                HarmonyInstance.Patch(attack,transpiler:new HarmonyMethod(typeof(EnemyDefensePlugin).GetMethod(nameof(Rewrite),BindingFlags.Static|BindingFlags.NonPublic)));
                Log.LogInfo("Player attack mechanical resistance and penetration controls installed.");
            }
            catch(Exception e)
            {
                if(attack!=null)HarmonyInstance.Unpatch(attack,HarmonyPatchType.All,HarmonyInstance.Id);
                Log.LogError("Enemy mechanical defenses not enabled: "+e);
            }
        }
        private static int Get(string key,int fallback)=>rules.TryGetValue(key,out int value)?value:fallback;
        private static double Penetration(object ammunition)
        {
            string name=ammunition.ToString();
            if(!name.StartsWith("Caliber_",StringComparison.Ordinal))return 0;
            string caliber=name.Split('_')[1];
            return Get("enemyPenetration"+caliber+"Percent",0)/100.0;
        }
        private static object CurrentPlayer()
        {
            var s=service.Invoke(null,null);
            var w=s==null?null:world.Invoke(s,null);
            return w==null?null:player.Invoke(w,null);
        }
        private static T EffectiveContext<T>(T original,object defense,object hit) where T:class
        {
            var p=CurrentPlayer();
            if(p==null||original==null||hit==null)return original;
            var target=owner.Invoke(defense,null);
            var attacker=source.GetValue(hit);
            if(target==null||attacker==null||ReferenceEquals(target,p))return original;
            Guid id=(Guid)actorId.Invoke(p,null);
            if(id==Guid.Empty||(Guid)sourceId.GetValue(attacker)!=id||(Guid)actorId.Invoke(target,null)==id)return original;
            double penetration=Penetration(ammo.GetValue(hit));
            double dt=Get("enemyMechanicalThresholdPercent",100)/100.0*(1-penetration);
            double dr=Get("enemyMechanicalResistancePercent",100)/100.0*(1-penetration);
            if(dt==1&&dr==1)return original;
            var clone=(T)Clone.Invoke(original,null);
            ScaleCopy(clone,original,threshold,dt);
            ScaleCopy(clone,original,resistance,dr);
            return clone;
        }
        private static void ScaleCopy(object clone,object original,FieldInfo field,double factor)
        {
            if(factor==1)return;
            var initial=(IDictionary)field.GetValue(original);
            var copy=(IDictionary)Activator.CreateInstance(field.FieldType);
            foreach(DictionaryEntry e in initial)copy.Add(e.Key,e.Value);
            if(copy.Contains(mechanical))copy[mechanical]=(double)copy[mechanical]*factor;
            field.SetValue(clone,copy);
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var output=new List<CodeInstruction>();int count=0;
            var helper=typeof(EnemyDefensePlugin).GetMethod(nameof(EffectiveContext),BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(nativeContext.ReturnType);
            foreach(var i in instructions)
            {
                output.Add(i);
                if(i.opcode==OpCodes.Call&&Equals(i.operand,nativeContext))
                {
                    output.Add(new CodeInstruction(OpCodes.Ldarg_0));
                    output.Add(new CodeInstruction(OpCodes.Ldarg_1));
                    output.Add(new CodeInstruction(OpCodes.Call,helper));
                    count++;
                }
            }
            if(count!=1)throw new InvalidDataException("Unexpected native ammunition context read count.");
            return output;
        }
    }
}
