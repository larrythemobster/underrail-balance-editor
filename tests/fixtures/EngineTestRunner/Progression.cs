using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

namespace UnderrailBalance.Testing
{
    public sealed partial class Runner
    {
        private static string Progression()
        {
            var player = T("e3q");
            var actorType = T("efk");
            var level = actorType.GetProperty("Level");
            var advance = Map(0x06002A71, "c2fb55774d2bb99ad2aeda64a0bcf4cd4ac81a448c4784c4c4e2d181b207785e", "e3q", "k");
            var cancel = Map(0x06002A74, "d4de166d115894fa202b4d666d4c0719ed556eea55f54fc473d069836fac204b", "e3q", "a");
            var confirm = Map(0x060026E2, "e9ff2ee5d5f384a6058a98e53d0b5eda4f602bf543737e44cd044cd9b3de7016", "iw", "b");
            var attrCheck = Map(0x0600C208, "33eb9e52ff971bf76f352d8ca6595d06b65cd4c73bd6f6f01862dffc3530827d", "c3p", "a");
            var skillCheck = Map(0x0600C2B4, "83858b3e0d5d37d8074922a70cf4508be592401cd88cf3c2872cc16eb4e58833", "b0a", "a");
            var dlc = (bool)Map(0x06000634, "26147021b6450c6e5b1f9fc7a7510d1ae75b4dca6bd74a57b2bb849e1977354c", "dk2", "f").Invoke(null, null);
            var actor = Activator.CreateInstance(player);
            level.SetValue(actor, 0, null);
            actorType.GetProperty("Name").SetValue(actor, "Progression test", null);
            var getters = new[] { "g", "h", "j", "f" }.Select(name => M(player, name)).ToArray();
            var setters = new[] { "b", "d", "f", "a" }.Select(name => M(player, name, typeof(int))).ToArray();
            Func<int[]> points = () => getters.Select(m => (int)m.Invoke(actor, null)).ToArray();
            Action clear = () => { foreach (var setter in setters) setter.Invoke(actor, new object[] { 0 }); };
            var stat = T("TimelapseVertigo.Rules.Characters.Stat`1").MakeGenericType(typeof(int));
            var strength = M(T("bn2"), "a", typeof(Type)).Invoke(actorType.GetProperty("BaseAbilities").GetValue(actor, null), new object[] { T("d3m") });
            var melee = M(T("ech"), "b", typeof(Type)).Invoke(actorType.GetProperty("Skills").GetValue(actor, null), new object[] { T("jk") });
            var screen = FormatterServices.GetUninitializedObject(T("iw"));
            const BindingFlags field = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            T("iw").GetField("k", field).SetValue(screen, actor);
            T("iw").GetField("a", field).SetValue(screen, Enum.ToObject(T("a9m"), 2));

            Func<MethodInfo, object, int> checkAllocation = (check, value) =>
            {
                var row = FormatterServices.GetUninitializedObject(check.DeclaringType);
                T("bbk").GetField("w", field).SetValue(row, value);
                int original = (int)M(stat, "f").Invoke(value, null);
                int firstRejected = original;
                var set = M(stat, "a", typeof(int));
                for (int n = original; n <= 250; n++)
                {
                    set.Invoke(value, new object[] { n });
                    if (!(bool)check.Invoke(row, null)) { firstRejected = n; break; }
                }
                set.Invoke(value, new object[] { original });
                if (!(bool)check.Invoke(row, null)) throw new InvalidOperationException("Allocation predicate rejected an available point.");
                var before = points();
                M(row.GetType(), "vb").Invoke(row, null);
                var expected = (int[])before.Clone();
                expected[check == attrCheck ? 0 : 1]--;
                if (!points().SequenceEqual(expected) || (int)M(stat, "f").Invoke(value, null) != original + 1)
                    throw new InvalidOperationException("Native allocation did not spend exactly one point.");
                M(row.GetType(), "vc").Invoke(row, null);
                if (!points().SequenceEqual(before) || (int)M(stat, "f").Invoke(value, null) != original)
                    throw new InvalidOperationException("Native allocation undo did not return the point.");
                return firstRejected;
            };
            var results = new List<object>();
            for (int next = 1; next <= (dlc ? 30 : 25); next++)
            {
                var snapshot = advance.Invoke(actor, null);
                var awarded = points();
                if ((int)level.GetValue(actor, null) != next) throw new InvalidOperationException("Native level did not advance once.");
                int xp = (int)M(player, "i").Invoke(actor, null);
                int? attributeCap = null, skillCap = null;
                if (next <= 4)
                {
                    if (awarded[0] > 0) attributeCap = checkAllocation(attrCheck, strength);
                    if (awarded[1] > 0) skillCap = checkAllocation(skillCheck, melee);
                }
                if (next == 4)
                {
                    cancel.Invoke(actor, new[] { snapshot });
                    if (points().Any(n => n != 0) || (int)level.GetValue(actor, null) != 3)
                        throw new InvalidOperationException("Cancel did not restore the previous level and point pools.");
                    advance.Invoke(actor, null);
                    if (!points().SequenceEqual(awarded) || (int)M(player, "i").Invoke(actor, null) != xp)
                        throw new InvalidOperationException("Retry duplicated or lost an award.");
                }
                // Exercise both branches of the Expedition award: no allocated ranks, then an allocated rank.
                if (next == 17 && dlc)
                {
                    var ranks = (IDictionary)M(actorType, "ba").Invoke(actor, null);
                    var rank = Activator.CreateInstance(T("f"));
                    M(T("f"), "a", typeof(int)).Invoke(rank, new object[] { 1 });
                    ranks.Add("progression-test-unmapped-rank", rank);
                }
                var info = new SerializationInfo(player, new FormatterConverter());
                ((ISerializable)actor).GetObjectData(info, new StreamingContext(StreamingContextStates.Persistence));
                if (!new[] { "PC1:BAPC", "PC1:SPC", "PC1:FC", "PC1:SP" }.Select(info.GetInt32).SequenceEqual(awarded))
                    throw new InvalidOperationException("Native save fields disagree with the allocated pools.");
                if (next == 1 || next == 16) CheckProgressionReload(player, actor, level, getters, awarded, next);
                results.Add(new { level = next, points = awarded, attributeCap, skillCap, xp });
                clear();
                if (!(bool)confirm.Invoke(screen, null)) throw new InvalidOperationException("Native confirmation rejected settled point pools.");
            }
            return Json(new { ok = true, suite = "progression", expedition = dlc, results });
        }

        private static void CheckProgressionReload(Type player, object actor, PropertyInfo level, MethodInfo[] getters, int[] points, int expectedLevel)
        {
            var serializer = T("eoq");
            var save = serializer.GetMethod("SerializeToBinary").MakeGenericMethod(player);
            var load = serializer.GetMethod("DeserializeFromBinary").MakeGenericMethod(player);
            long version = (long)T("eh9").GetField("c").GetValue(null);
            using (var data = (Stream)save.Invoke(null, new[] { actor, null, null, (object)version, true, true }))
            {
                var restored = load.Invoke(null, new object[] { data, null, true, true });
                if ((int)level.GetValue(restored, null) != expectedLevel ||
                    !getters.Select(m => (int)m.Invoke(restored, null)).SequenceEqual(points))
                    throw new InvalidOperationException("Loading a detached character changed progression at level " + expectedLevel);
            }
        }
    }
}
