using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;

namespace UnderrailBalance.Plugin
{
    internal sealed class SteamBuild
    {
        private const string ExeHash = "c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c";
        private static readonly Guid Mvid = new Guid("36eb253f-6e79-4887-af36-33cd9f957ba4");

        internal readonly MethodInfo LoadDefinition;
        internal readonly MethodInfo GetDamage;
        internal readonly MethodInfo GetDamageType;
        internal readonly MethodInfo GetAttackAp;
        internal readonly MethodInfo SetAttackAp;
        internal readonly ConstructorInfo RangeConstructor;
        internal readonly object Mechanical;

        private SteamBuild(MethodInfo loadDefinition, MethodInfo getDamage, MethodInfo getDamageType,
            MethodInfo getAttackAp, MethodInfo setAttackAp, ConstructorInfo rangeConstructor, object mechanical)
        {
            LoadDefinition = loadDefinition;
            GetDamage = getDamage;
            GetDamageType = getDamageType;
            GetAttackAp = getAttackAp;
            SetAttackAp = setAttackAp;
            RangeConstructor = rangeConstructor;
            Mechanical = mechanical;
        }

        internal static SteamBuild Resolve(string executablePath)
        {
            string hash;
            using (var exe = File.OpenRead(executablePath))
            using (var sha = SHA256.Create())
                hash = Hex(sha.ComputeHash(exe));
            if (hash != ExeHash)
                throw new InvalidDataException("Unsupported executable SHA-256: " + hash);
            if (IntPtr.Size != 4)
                throw new InvalidDataException("Underrail requires an x86 host.");

            var matches = AppDomain.CurrentDomain.GetAssemblies().Where(a =>
                !a.IsDynamic && !a.ReflectionOnly && !string.IsNullOrEmpty(a.Location) &&
                string.Equals(Path.GetFullPath(a.Location), Path.GetFullPath(executablePath), StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length != 1 || matches[0].ManifestModule.ModuleVersionId != Mvid)
                throw new InvalidDataException("Expected one unmodified game assembly loaded from the selected path.");

            var module = matches[0].ManifestModule;
            var load = Verify(module, 0x06008902, "069ea58ac0cd9fc1a66c5eb9730c804be6ba53bff3ee9d7a5897633d454ec4b9") as MethodInfo;
            var getDamage = Verify(module, 0x06008973, "7edd61d0f1567a5cb63e3a2592d3bac2a05460a8aa0911618d4749826237b7a5") as MethodInfo;
            var getType = Verify(module, 0x06009d93, "de79ebc966f6e6ebb8a90ed76e92aa06172bea9303ed39e8c110f69821ce0f07") as MethodInfo;
            var getAp = Verify(module, 0x0600898f, "cf251722e954eca66b64037acf693b59decf66a5e1754173c8eb613be9336f57") as MethodInfo;
            var setAp = Verify(module, 0x06008990, "6c4c6fe8154604a1bfbcc7b9fa205a1f28f34bb88b8e9017b43ae3d1449e8a92") as MethodInfo;
            var ctor = Verify(module, 0x06009d9c, "c1771a4502f804e1c77b1c41b2762206bc49c2a374782717bd62f1ce7383261d") as ConstructorInfo;
            if (load == null || getDamage == null || getType == null || getAp == null || setAp == null || ctor == null ||
                !load.IsStatic || load.DeclaringType.FullName != "ez2" || load.ReturnType.FullName != "bk3" ||
                !ParametersAre(load, typeof(string), typeof(bool)) ||
                getDamage.IsStatic || getDamage.DeclaringType.FullName != "bke" ||
                !load.ReturnType.IsAssignableFrom(getDamage.DeclaringType) || !ParametersAre(getDamage) ||
                !typeof(IList).IsAssignableFrom(getDamage.ReturnType) || !getDamage.ReturnType.IsGenericType ||
                getDamage.ReturnType.GetGenericArguments()[0] != ctor.DeclaringType ||
                getAp.IsStatic || getAp.DeclaringType != getDamage.DeclaringType ||
                getAp.ReturnType != typeof(int) || !ParametersAre(getAp) ||
                setAp.IsStatic || setAp.DeclaringType != getDamage.DeclaringType ||
                setAp.ReturnType != typeof(void) || !ParametersAre(setAp, typeof(int)) ||
                getType.IsStatic || getType.DeclaringType != ctor.DeclaringType || !ParametersAre(getType) ||
                ctor.DeclaringType.FullName != "a1q" || !ctor.DeclaringType.IsValueType ||
                !getType.ReturnType.IsEnum || getType.ReturnType.FullName != "TimelapseVertigo.Rules.Combat.DamageType" ||
                !ParametersAre(ctor, getType.ReturnType, typeof(int), typeof(int)))
                throw new InvalidDataException("Mapped game methods have unexpected signatures.");

            var mechanical = Enum.Parse(getType.ReturnType, "Mechanical");
            if (Convert.ToInt32(mechanical) != 0)
                throw new InvalidDataException("Mapped mechanical damage enum has changed.");
            return new SteamBuild(load, getDamage, getType, getAp, setAp, ctor, mechanical);
        }

        internal static MethodBase Verify(Module module, int token, string expectedHash)
        {
            var method = module.ResolveMethod(token);
            var bytes = method.GetMethodBody()?.GetILAsByteArray();
            using (var sha = SHA256.Create())
                if (bytes == null || Hex(sha.ComputeHash(bytes)) != expectedHash)
                    throw new InvalidDataException("Mapped method IL has changed: 0x" + token.ToString("x8"));
            return method;
        }

        private static bool ParametersAre(MethodBase method, params Type[] expected)
        {
            var parameters = method.GetParameters();
            if (parameters.Length != expected.Length)
                return false;
            for (int i = 0; i < expected.Length; i++)
                if (parameters[i].ParameterType != expected[i])
                    return false;
            return true;
        }

        private static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
    }
}
