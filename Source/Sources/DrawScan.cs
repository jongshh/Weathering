using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using Verse;

namespace Weathering.Sources
{
    internal static class DrawScan
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Dictionary<MethodBase, Type> answers = new Dictionary<MethodBase, Type>();
        private static OpCode[] oneByte, twoByte;

        internal static int Unreadable;
        internal static string LastUnreadable = "none";

        internal static Type BaseCalled(MethodBase method)
        {
            if (method == null) return null;
            Type answer;
            lock (answers)
            {
                if (answers.TryGetValue(method, out answer)) return answer;
            }
            try
            {
                answer = Scan(method);
            }
            catch (Exception e)
            {
                answer = null;
                Unreadable++;
                LastUnreadable = (method.DeclaringType != null ? method.DeclaringType.FullName : "?") + "." + method.Name + ": " + e.GetType().Name;
            }
            lock (answers)
            {
                answers[method] = answer;
            }
            return answer;
        }

        internal static bool Calls(MethodBase method, Type declaring, string name)
        {
            if (method == null || declaring == null) return false;
            try
            {
                Type owner = method.DeclaringType;
                MethodBody body = method.GetMethodBody();
                byte[] il = body != null ? body.GetILAsByteArray() : null;
                if (owner == null || il == null) return false;
                if (oneByte == null) LoadOpCodes();
                Type[] typeArguments = owner.IsGenericType ? owner.GetGenericArguments() : null;
                Type[] methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
                int at = 0;
                while (at < il.Length)
                {
                    OpCode code;
                    byte first = il[at++];
                    if (first == 0xFE && at < il.Length) code = twoByte[il[at++]];
                    else code = oneByte[first];
                    int operand = OperandSize(code, il, at);
                    if ((code == OpCodes.Call || code == OpCodes.Callvirt) && at + 4 <= il.Length)
                    {
                        MethodBase called = method.Module.ResolveMethod(BitConverter.ToInt32(il, at), typeArguments, methodArguments);
                        if (called != null && called.Name == name && called.DeclaringType != null && declaring.IsAssignableFrom(called.DeclaringType)) return true;
                    }
                    at += operand;
                }
            }
            catch (Exception e)
            {
                Unreadable++;
                LastUnreadable = (method.DeclaringType != null ? method.DeclaringType.FullName : "?") + "." + method.Name + ": " + e.GetType().Name;
            }
            return false;
        }

        internal static bool Reads(MethodBase method, Type declaring, string name)
        {
            if (method == null || declaring == null) return false;
            try
            {
                Type owner = method.DeclaringType;
                MethodBody body = method.GetMethodBody();
                byte[] il = body != null ? body.GetILAsByteArray() : null;
                if (owner == null || il == null) return false;
                if (oneByte == null) LoadOpCodes();
                Type[] typeArguments = owner.IsGenericType ? owner.GetGenericArguments() : null;
                Type[] methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
                int at = 0;
                while (at < il.Length)
                {
                    OpCode code;
                    byte first = il[at++];
                    if (first == 0xFE && at < il.Length) code = twoByte[il[at++]];
                    else code = oneByte[first];
                    int operand = OperandSize(code, il, at);
                    if ((code == OpCodes.Ldsfld || code == OpCodes.Ldfld) && at + 4 <= il.Length)
                    {
                        FieldInfo read = method.Module.ResolveField(BitConverter.ToInt32(il, at), typeArguments, methodArguments);
                        if (read != null && read.Name == name && read.DeclaringType == declaring) return true;
                    }
                    at += operand;
                }
            }
            catch (Exception e)
            {
                Unreadable++;
                LastUnreadable = (method.DeclaringType != null ? method.DeclaringType.FullName : "?") + "." + method.Name + ": " + e.GetType().Name;
            }
            return false;
        }

        internal static List<MethodBase> OwnCalled(MethodBase method)
        {
            var found = new List<MethodBase>();
            if (method == null) return found;
            try
            {
                Type owner = method.DeclaringType;
                MethodBody body = method.GetMethodBody();
                byte[] il = body != null ? body.GetILAsByteArray() : null;
                if (owner == null || il == null) return found;
                if (oneByte == null) LoadOpCodes();
                Type[] typeArguments = owner.IsGenericType ? owner.GetGenericArguments() : null;
                Type[] methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
                int at = 0;
                while (at < il.Length)
                {
                    OpCode code;
                    byte first = il[at++];
                    if (first == 0xFE && at < il.Length) code = twoByte[il[at++]];
                    else code = oneByte[first];
                    int operand = OperandSize(code, il, at);
                    if ((code == OpCodes.Call || code == OpCodes.Callvirt) && at + 4 <= il.Length)
                    {
                        MethodBase called = method.Module.ResolveMethod(BitConverter.ToInt32(il, at), typeArguments, methodArguments);
                        if (called != null && called.DeclaringType == owner && called != method && !found.Contains(called)) found.Add(called);
                    }
                    at += operand;
                }
            }
            catch (Exception e)
            {
                Unreadable++;
                LastUnreadable = (method.DeclaringType != null ? method.DeclaringType.FullName : "?") + "." + method.Name + ": " + e.GetType().Name;
                found.Clear();
            }
            return found;
        }

        internal static MethodInfo Find(Type type, string name, Type[] parameters)
        {
            return type != null ? type.GetMethod(name, Any, null, parameters, null) : null;
        }

        private static Type Scan(MethodBase method)
        {
            Type owner = method.DeclaringType;
            MethodBody body = method.GetMethodBody();
            byte[] il = body != null ? body.GetILAsByteArray() : null;
            if (owner == null || il == null)
            {
                Unreadable++;
                LastUnreadable = (owner != null ? owner.FullName : "?") + "." + method.Name + ": no body";
                return null;
            }
            if (oneByte == null) LoadOpCodes();
            ParameterInfo[] own = method.GetParameters();
            Type[] typeArguments = owner.IsGenericType ? owner.GetGenericArguments() : null;
            Type[] methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
            int at = 0;
            while (at < il.Length)
            {
                OpCode code;
                byte first = il[at++];
                if (first == 0xFE && at < il.Length) code = twoByte[il[at++]];
                else code = oneByte[first];
                int operand = OperandSize(code, il, at);
                if (code == OpCodes.Call && at + 4 <= il.Length)
                {
                    int token = BitConverter.ToInt32(il, at);
                    MethodBase called = method.Module.ResolveMethod(token, typeArguments, methodArguments);
                    if (called != null && called.Name == method.Name && called.DeclaringType != null && called.DeclaringType != owner
                        && called.DeclaringType.IsAssignableFrom(owner) && SameParameters(own, called.GetParameters()))
                        return called.DeclaringType;
                }
                at += operand;
            }
            return null;
        }

        private static bool SameParameters(ParameterInfo[] a, ParameterInfo[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i].ParameterType != b[i].ParameterType) return false;
            return true;
        }

        private static int OperandSize(OpCode code, byte[] il, int at)
        {
            switch (code.OperandType)
            {
                case OperandType.InlineNone:
                    return 0;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    return 1;
                case OperandType.InlineVar:
                    return 2;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    return 8;
                case OperandType.InlineSwitch:
                    return at + 4 <= il.Length ? 4 + 4 * BitConverter.ToInt32(il, at) : 4;
                default:
                    return 4;
            }
        }

        private static void LoadOpCodes()
        {
            var one = new OpCode[256];
            var two = new OpCode[256];
            foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType != typeof(OpCode)) continue;
                var code = (OpCode)field.GetValue(null);
                ushort value = unchecked((ushort)code.Value);
                if (code.Size == 1) one[value & 0xFF] = code;
                else if ((value >> 8) == 0xFE) two[value & 0xFF] = code;
            }
            twoByte = two;
            oneByte = one;
        }

        internal sealed class Trace
        {
            internal readonly List<string> calls = new List<string>();
            internal readonly List<FieldInfo> own = new List<FieldInfo>();
            internal readonly List<float> numbers = new List<float>();
        }

        internal static Trace TraceOf(MethodBase method, bool own = true)
        {
            if (method == null) return null;
            try
            {
                Type owner = method.DeclaringType;
                MethodBody body = method.GetMethodBody();
                byte[] il = body != null ? body.GetILAsByteArray() : null;
                if (owner == null || il == null) return null;
                if (oneByte == null) LoadOpCodes();
                Type[] typeArguments = owner.IsGenericType ? owner.GetGenericArguments() : null;
                Type[] methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
                var trace = new Trace();
                int at = 0;
                while (at < il.Length)
                {
                    OpCode code;
                    byte first = il[at++];
                    if (first == 0xFE && at < il.Length) code = twoByte[il[at++]];
                    else code = oneByte[first];
                    int operand = OperandSize(code, il, at);
                    if ((code == OpCodes.Call || code == OpCodes.Callvirt || code == OpCodes.Newobj) && at + 4 <= il.Length)
                    {
                        MethodBase called = method.Module.ResolveMethod(BitConverter.ToInt32(il, at), typeArguments, methodArguments);
                        Type by = called != null ? called.DeclaringType : null;
                        trace.calls.Add((own && by == owner ? "SELF" : by != null ? by.FullName : "?") + "::" + (called != null ? called.Name : "?"));
                    }
                    else if ((code == OpCodes.Ldfld || code == OpCodes.Ldsfld || code == OpCodes.Ldflda || code == OpCodes.Ldsflda) && at + 4 <= il.Length)
                    {
                        FieldInfo read = method.Module.ResolveField(BitConverter.ToInt32(il, at), typeArguments, methodArguments);
                        if (own && read != null && read.DeclaringType == owner) trace.own.Add(read);
                    }
                    else if (code == OpCodes.Ldc_R4 && at + 4 <= il.Length)
                    {
                        trace.numbers.Add(BitConverter.ToSingle(il, at));
                    }
                    at += operand;
                }
                return trace;
            }
            catch (Exception e)
            {
                Unreadable++;
                LastUnreadable = (method.DeclaringType != null ? method.DeclaringType.FullName : "?") + "." + method.Name + ": " + e.GetType().Name;
                return null;
            }
        }

        internal static bool SameBody(MethodBase method, MethodBase game)
        {
            Trace mine = TraceOf(method, false), theirs = TraceOf(game, false);
            if (mine == null || theirs == null || mine.calls.Count != theirs.calls.Count || mine.numbers.Count != theirs.numbers.Count) return false;
            for (int i = 0; i < theirs.calls.Count; i++)
                if (mine.calls[i] != theirs.calls[i]) return false;
            for (int i = 0; i < theirs.numbers.Count; i++)
                if (mine.numbers[i] != theirs.numbers[i]) return false;
            return true;
        }

        internal static Func<ThingComp, float> CompReader(FieldInfo field)
        {
            if (field == null || field.FieldType != typeof(float) || field.DeclaringType == null) return null;
            ParameterExpression comp = Expression.Parameter(typeof(ThingComp), "comp");
            Expression read = field.IsStatic ? Expression.Field(null, field) : Expression.Field(Expression.Convert(comp, field.DeclaringType), field);
            return Expression.Lambda<Func<ThingComp, float>>(read, comp).Compile();
        }

        internal static Func<TOwner, TValue> Reader<TOwner, TValue>(string name)
        {
            FieldInfo field = typeof(TOwner).GetField(name, Any);
            if (field == null || field.FieldType != typeof(TValue)) return null;
            ParameterExpression owner = Expression.Parameter(typeof(TOwner), "owner");
            Expression read = field.IsStatic ? Expression.Field(null, field) : Expression.Field(owner, field);
            return Expression.Lambda<Func<TOwner, TValue>>(read, owner).Compile();
        }
    }
}
