using System;
using System.Collections.Generic;
using System.IO;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace UnderrailBalance.Plugin
{
    // Only replace reviewed reads. The native maximum getter stays untouched:
    // crafting and attachment application read it to calculate stored values.
    // The classification comparisons against the native melee sentinel remain raw.
    internal static class MaximumRangePatch
    {
        private sealed class Site
        {
            internal readonly int Maximum, SkipFirst, Optimal;
            internal Site(int maximum,int skipFirst,int optimal)
            {Maximum=maximum;SkipFirst=skipFirst;Optimal=optimal;}
        }
        private static readonly Dictionary<MethodBase,Site> Sites=new Dictionary<MethodBase,Site>();
        private static MethodInfo maximum,optimal;
        private static MethodInfo precision;
        private static Type rapid,point;
        private static Func<object,object> weaponDefinition;
        private static Func<object,object,double,double> nativePrecision;
        private static readonly MethodInfo AdjustPrecision=typeof(MaximumRangePatch).GetMethod(nameof(Precision),BindingFlags.Static|BindingFlags.NonPublic);
        private static readonly MethodInfo ReplaceMaximum=typeof(FirearmExtraPatch).GetMethod("MaximumRange",BindingFlags.Static|BindingFlags.NonPublic);
        private static readonly MethodInfo ReplaceOptimal=typeof(FirearmExtraPatch).GetMethod("OptimalRange",BindingFlags.Static|BindingFlags.NonPublic);
        private static readonly MethodInfo Transpiler=typeof(MaximumRangePatch).GetMethod("Rewrite",BindingFlags.Static|BindingFlags.NonPublic);

        internal static void Install(Harmony harmony,MethodInfo maximumGetter,MethodInfo optimalGetter)
        {
            if(Sites.Count!=0)throw new InvalidOperationException("Range patch already installed.");
            if(maximumGetter.ReturnType!=typeof(float)||optimalGetter.ReturnType!=typeof(float)||
                maximumGetter.GetParameters().Length!=0||optimalGetter.GetParameters().Length!=0||
                maximumGetter.IsStatic||optimalGetter.IsStatic||maximumGetter.DeclaringType!=optimalGetter.DeclaringType)
                throw new InvalidDataException("Unexpected weapon range getters.");
            maximum=maximumGetter;optimal=optimalGetter;
            var module=maximum.Module;
            void Add(int token,string hash,string type,string method,int calls,int skipFirst,int optimalCalls)
            {
                var target=SteamBuild.Verify(module,token,hash) as MethodInfo;
                if(target==null||target.DeclaringType.FullName!=type||target.Name!=method)
                    throw new InvalidDataException("Unexpected maximum range mapping: "+token.ToString("x8"));
                Sites.Add(target,new Site(calls,skipFirst,optimalCalls));
            }
            try
            {
                // AI distance checks, navigation and attack selection, combat actions,
                // targeting radii, tooltips, accuracy fallback and burst distance.
            Add(0x0600143c,"224b550496a2da90b7a3e423f3eecc5a03aa79bbaefac5c1ff7a0380893c64e2","azc+a","a",1,0,0);
            Add(0x0600149b,"2df4d67d9cf98506eea012b0e1f0714e4fa9c70450bb1017c6895d0e0f40cc30","esk","cw",1,0,0);
            Add(0x060014a1,"2305273f91bad03cbc7a30d8af72e17c6bce8c9940003dc703ebfb995a1939d5","esk","cs",1,0,0);
            Add(0x060014a4,"dedd8e02be3893240b4ecb3bb0140247439a466d4905fd1cf64793c739a8d691","esk","cp",1,0,0);
            Add(0x060014a5,"195e989da4a43f040a853665bdb79b0a16fd7a916fa3a383a652f02f25cb5790","esk","co",1,0,0);
            Add(0x060014a6,"0e41b068720071bf1d81620b1ffa9e356f11bf44ff805455091415264862a399","esk","cn",1,0,0);
            Add(0x060014b3,"c8f68a113f80d862c8abc4cabe386ef526c5b4e7b34ccc810258318ba1fdb972","esk","ca",1,0,0);
            Add(0x060014c7,"60be558887604bc36a23403a27016bb4d6952ea3654156488ca0383d63941ab5","esk","bq",1,0,0);
            Add(0x060014d6,"3914f142044bde4ade9543d6dcca68d63de55589e71e3e27b402244b6681bf6d","esk","bb",1,0,0);
            Add(0x060014d7,"993d8dc3432fe4e5b4ed53fb5833446bbe6d949683d353db715350a7ffe87678","esk","ba",1,0,0);
            Add(0x060014d8,"7b6dc944050985abb72db494751a08c9723362c2a3345fce67d52ddd471da1a7","esk","a9",1,0,0);
            Add(0x06001514,"d76f54af3ae66e14f94cd8fd2af2562466ee54c1f0c40c38c01d63a682b48428","esk","b",1,0,0);
            Add(0x06001517,"45d9c840e148ccdd7a9b4068d63b0c79063c2160cd5512d09537e9ed450ad511","esk","a",1,0,0);
            Add(0x0600154b,"addafcdf9aecdcbad30d33985889c0c08a067ae3feda756e8d2c5e802c51b318","js","b",1,0,0);
            Add(0x06001573,"17e16411e58936a9cf64c6eba91be048ef289031ddd377189df1e202c9804573","epv","b",1,0,0);
            Add(0x0600157e,"7ed76819a9d0c6b41fc89223fcf35419c3ef5e5065a827c6b7139795d7ff4310","w6","a",1,0,0);
            Add(0x0600158e,"10262fd6dafb1074c8fbae855a936be21a6097bee91f3936cdeba3d27474f724","bh7","a",1,0,0);
            Add(0x0600158f,"6cce52e69a571ab7d35150367f1d90e1b88cbf8984fbf0de64a6654ac4376f5d","bh7","a",1,0,0);
            Add(0x060015a0,"6ac418f8e57628214141478d0dc2e6931dbba159c6490cd38030184e31826a19","a78","a",1,0,0);
            Add(0x060015a1,"c2252374af0f54d972e7c6fe574e5c7f7c28994cfd44ca8a949e522fa7072c41","a78","a",1,0,0);
            Add(0x060015f5,"7a8c189251ec2fb62ba0d791ce27c3f42d88c9bfc13e410302dd617e055ffb1a","chn","a",1,0,0);
            Add(0x060015f6,"392feb086bba11f29174284ecf4edc7a17273f4b56c687cf4f123000c39e74dd","chn","a",1,0,0);
            Add(0x06001618,"5839695b16972e8d58795d1fc5e819ca908cb2f9c606f237b98a1f45edf25f31","ake","c",1,0,0);
            Add(0x06001673,"224b550496a2da90b7a3e423f3eecc5a03aa79bbaefac5c1ff7a0380893c64e2","amk+a","b",1,0,0);
            Add(0x0600169c,"2441313608a5306f253d741998ad8e83504700d97590c3850804b242a77a8ae5","dzw+a","c",1,0,0);
            Add(0x06001818,"350d1a52681a9d9bfd075ff87285635e7b9160bb87902882d35aafa36c5f5fa2","b4a","a",2,0,0);
            Add(0x06001831,"7ac139166ca45b5137e8291ad9c160bc8d7d3ff05e4dfdd35dee1011146cdd38","cf4","a",1,0,0);
            Add(0x060019a8,"fcb9698c554ad2d28c18c4a3f81ce25718a8ed84f3f735525bbe688c2591632f","bwv","ak",1,0,0);
            Add(0x06001d81,"4885faed620544b116c4e4f885945696776ca17695343362fd6c967c3b41245b","uy","km",1,0,0);
            Add(0x06001d85,"b41f99329b0fb3f987b392dc260b6d9208ee7574c3346142b17bb3332ad09208","rv","km",1,0,0);
            Add(0x06001d8a,"1d62d2c5c03549759ba4a443238cb54a25f8060e4b6f7bf105be2e76f49284ed","cta","acj",1,0,0);
            Add(0x060025c0,"ab7f7271ec02e39668bedf76e7a5d805c7834d5f4fde232367ec78825ec84b5e","dka","b",1,0,0);
            Add(0x060026b4,"e71b6e3323ad60e34fe28b064dc57be137996b6c1814c754a830557345e2992f","dm1","yf",1,0,2);
            Add(0x060026bb,"ce4a9245e138eb4efd4d5d3738790a1184c05d3c1c622adf376cf5de8ebaf6f1","dm1","f",3,0,3);
            Add(0x060027fe,"5d03bcddbf6d98ac13a56519ee5c046b2bbc34fe1376fe2a628eddbd80df5f77","mm","ei",1,0,0);
            Add(0x06006fe3,"b64fb7efc4073a9db4943ac4b3a2c45e7a80050348649c7550a6a9644f8a372e","es3","c",1,0,0);
            Add(0x060072c8,"a994558a09e28c5f344c055e6ff0a45b2f1fe018b068857ddea855796e91b4b7","bo5","zj",1,0,0);
            Add(0x06007308,"c2b7b3343d58b24a7536b6a92a7367120910901e039ebe44d67197e9d8402371","ec6+a","fr",3,0,0);
            Add(0x06007405,"02d6d282b805192d16fdb5cf581de946ca428a06f24a4754aef1856847d1bc04","btk","a",3,1,0);
            Add(0x060079d5,"290e24d5ab27700d5ebe76666ea0702a67e0189160ca782b4aa2aa704181fbcd","s","fr",1,0,0);
            Add(0x06007a8a,"575376f106b899780f3fda9a231c30a3651beda5529143ba0d27c71486f378aa","avt","fr",3,0,0);
            Add(0x060082f2,"e8a19a3d322e9bd5427be28a7c66f8d208f94db1ccf1ab6681997ac034ca988f","bon","f0",1,0,0);
            Add(0x060083f0,"0d8a88bcae5b775cf0df45222666b04135f684915e4676c7582d8b20d9df57af","d54","a",1,0,0);
            Add(0x060083fd,"c920231dad9e8a99699a4fbc5ac0cf79f699188f0b4acfbfdacdb475fea28e4c","enc","fr",3,0,0);
            Add(0x06009d28,"5d717be9650693a53cb13181a9dd04fe34e09b24963cd974eefe9d9a3dc812b8","euf","a",1,0,0);
            // A direct x86 Harmony detour of either double-return instance method
            // shifts the invocation arguments. Keep virtual dispatch in managed code.
            BindPrecision(module);
            Add(0x06007423,"a01c529b54df15db5b88af4cb72a520574ff4009c73ba494b853dea5840b744d","awq","a",0,0,0);
            Add(0x06007424,"b467f24a38e31e08ff88be2d17018dddda53458da216bc5db16a34266608ebd1","awq","a",0,0,0);
            Add(0x06008332,"37960134c2e6cfbd3e9b8f7ce912561c55ec8b49c62acc8d8dffd1bebdefcc6e","nt","fr",0,0,0);
            Add(0x0600b200,"0d8a88bcae5b775cf0df45222666b04135f684915e4676c7582d8b20d9df57af","c91","a",1,0,0);
            Add(0x0600b26a,"3f77b609166a342d9d49f907b8fb6cd676a32ee71b36ab82ebbecfc0f2d56021","d9w","f0",1,0,0);
            Add(0x0600b3a3,"a3b9e77a4cd7d44e96ecc5b05f9636f8e7cd4f8b0ec030dd0438c036f7f7d4ec","dhh","f0",1,0,0);
            Add(0x0600bef2,"be029b6012a5dd66323e7d15c8a04001554976be4cbf4089e09c6890138abc01","cq4","g",3,1,0);
                foreach(var site in Sites.Keys)
                    harmony.Patch(site,transpiler:new HarmonyMethod(Transpiler));
            }
            catch
            {
                foreach(var site in Sites.Keys)harmony.Unpatch(site,Transpiler);
                Sites.Clear();
                throw;
            }
        }

        private static void BindPrecision(Module module)
        {
            precision=(MethodInfo)SteamBuild.Verify(module,0x060082ED,"b215a85bc1370c7d1d5305895fb00d3a764963c310a61a7d71ee5a894ca680d8");
            var context=module.Assembly.GetType("cnm",true);
            Type Attack(int token,string hash,string name)
            {
                var method=(MethodInfo)SteamBuild.Verify(module,token,hash);
                if(method.DeclaringType.FullName!=name||method.GetBaseDefinition()!=precision)
                    throw new InvalidDataException("Unexpected precision override: "+name);
                return method.DeclaringType;
            }
            rapid=Attack(0x0600b0fd,"b2d9199be947f270665f1c9b0c0a5e812c39b30bfcfc14dec8ca7480949c24ee","uw");
            point=Attack(0x0600b111,"602230d1f007c41ee28cb1d724076bc3ffa060e2ea4a690ce0e4089d8cf67d91","d5j");
            var action=Expression.Parameter(typeof(object));
            var invocation=Expression.Parameter(typeof(object));
            var distance=Expression.Parameter(typeof(double));
            var typed=Expression.Convert(invocation,context);
            var resolve=Expression.Call(typed,context.GetMethod("b8",Type.EmptyTypes));
            var actor=Expression.Variable(resolve.Type);
            var weapon=Expression.Call(Expression.Property(actor,"Offense"),"u",Type.EmptyTypes);
            var definition=Expression.Property(weapon,"TypedDefinition");
            var lookup=Expression.Block(new[]{actor},Expression.Assign(actor,resolve),
                Expression.Condition(Expression.ReferenceEqual(actor,Expression.Constant(null,actor.Type)),
                    Expression.Constant(null,definition.Type),definition));
            weaponDefinition=Expression.Lambda<Func<object,object>>(lookup,invocation).Compile();
            var call=Expression.Call(Expression.Convert(action,precision.DeclaringType),precision,typed,distance);
            nativePrecision=Expression.Lambda<Func<object,object,double,double>>(call,action,invocation,distance).Compile();
        }

        private static double Precision(object action,object invocation,double distance)
        {
            // Both penalties scale only the distance beyond two tiles. Preserve
            // native clamping, Point Shot specialization and every other attack.
            if(distance>2&&invocation!=null&&(action.GetType()==rapid||action.GetType()==point))
            {
                var definition=weaponDefinition(invocation);
                var rule=PistolReadPatch.RuleFor(definition);
                if(rule!=null)
                {
                    float raw=(float)maximum.Invoke(definition,null);
                    float effective=rule.MaximumRangeValue(raw);
                    if(raw!=effective)distance=2+(distance-2)*Math.Max(1f,raw)/Math.Max(1f,effective);
                }
            }
            return nativePrecision(action,invocation,distance);
        }

        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,MethodBase original)
        {
            var site=Sites[original];
            var output=new List<CodeInstruction>();
            int maxCount=0,optCount=0,precisionCount=0;
            foreach(var instruction in instructions)
            {
                if(instruction.opcode==OpCodes.Callvirt&&Equals(instruction.operand,precision))
                {
                    precisionCount++;instruction.opcode=OpCodes.Call;instruction.operand=AdjustPrecision;
                }
                else if(instruction.opcode==OpCodes.Callvirt&&Equals(instruction.operand,maximum))
                {
                    if(++maxCount>site.SkipFirst)
                    {instruction.opcode=OpCodes.Call;instruction.operand=ReplaceMaximum;}
                }
                else if(site.Optimal>0&&instruction.opcode==OpCodes.Callvirt&&Equals(instruction.operand,optimal))
                {
                    optCount++;instruction.opcode=OpCodes.Call;instruction.operand=ReplaceOptimal;
                }
                output.Add(instruction);
            }
            if(maxCount!=site.Maximum||optCount!=site.Optimal||(site.Maximum==0&&site.Optimal==0&&precisionCount!=1))
                throw new InvalidDataException("Maximum range read count mismatch: "+original+" "+maxCount+"/"+optCount);
            return output;
        }
    }
}
