using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pachari.Tests
{
    /// <summary>One case of a test that runs with <see cref="Cases"/>: what [TestCase] is for a test that counts each case by itself.</summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class CaseAttribute : Attribute
    {
        public readonly object[] Values;
        public string Name;
        public CaseAttribute(params object[] values) => Values = values ?? new object[] { null };
    }

    // One case alone: UnityEditor's process needs PACHARI_CASE = a part of its name, e.g. run Environment.SetEnvironmentVariable("PACHARI_CASE", "hobgoblin_chief, melee") there, start the test, and set it to null again.
    /// <summary>
    /// One test for many cases of the same rule. The method with the cases has the same name and stays as it was, with [Values] and the like at its parameters or
    /// with [Case] above it, only private:
    /// <code>[Test] public void NobodyFalls() => Cases.Run(this);
    /// private void NobodyFalls([Values("melee", "magic")] string style) { ... }</code>
    /// Every case runs, also after one that failed or threw, and each with a [SetUp] and [TearDown] of its own. The message names each case that failed.
    /// </summary>
    public static class Cases
    {
        public const string Only = "PACHARI_CASE";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        public static void Run(object fixture, [CallerMemberName] string test = null)
        {
            var type = fixture.GetType();
            var method = type.GetMethods(Any).Single(m => m.Name == test && m.GetParameters().Length > 0);
            Run(All(type, method).Select(c => (c.name, (Action)(() => Invoke(method, fixture, c.values)))).ToList(), () => { Call(fixture, typeof(TearDownAttribute)); Call(fixture, typeof(SetUpAttribute)); });
        }

        /// <summary>For a test that makes its cases itself, on one page or with one fighter for all of them.</summary>
        /// <param name="between">What has to be put back between two cases.</param>
        public static void Run(IReadOnlyList<(string name, Action test)> cases, Action between = null)
        {
            if (cases.Count == 0) Assert.Fail("0 cases: nothing was tested");
            string only = Environment.GetEnvironmentVariable(Only);
            var chosen = string.IsNullOrEmpty(only) ? cases : cases.Where(c => c.name.Contains(only)).ToList();
            if (chosen.Count == 0) Assert.Ignore($"{Only} is \"{only}\", and none of these {cases.Count} cases has it in its name, for example {cases[0].name}");
            var failed = new List<string>();
            int ran = 0;
            string now = "";
            void Hear(string text, string stack, LogType kind)
            {
                if (kind is LogType.Error or LogType.Exception or LogType.Assert && !LogAssert.ignoreFailingMessages) failed.Add($"{now}: it logged an error: {text}");
            }
            Application.logMessageReceived += Hear;
            try
            {
                foreach (var (name, test) in chosen)
                {
                    now = name;
                    try
                    {
                        if (ran > 0)
                        {
                            between?.Invoke();
                            LogAssert.ignoreFailingMessages = false; // as at the beginning of every test; closing a page switches it on
                        }
                        test();
                    }
                    catch (Exception e)
                    {
                        while (e is TargetInvocationException { InnerException: { } inner }) e = inner;
                        if (e is SuccessException) { }
                        else if (e is IgnoreException or InconclusiveException) TestContext.WriteLine($"not decided: {name}: {e.Message}");
                        else failed.Add($"{name}: {(e is AssertionException ? e.Message.Trim() : e.ToString())}");
                    }
                    ran++;
                }
            }
            finally { Application.logMessageReceived -= Hear; }
            if (ran != chosen.Count) failed.Add($"only {ran} of {chosen.Count} cases ran");
            if (failed.Count > 0) Assert.Fail($"{failed.Count} faults in {ran} of {cases.Count} cases:\n" + string.Join("\n", failed));
            if (chosen.Count < cases.Count) Assert.Inconclusive($"{Only}: only {ran} of {cases.Count} cases ran, and they are fine");
            TestContext.WriteLine($"{ran} of {cases.Count} cases");
        }

        private static void Invoke(MethodInfo method, object fixture, object[] values) => method.Invoke(method.IsStatic ? null : fixture, values);

        // The base class sets up first and tears down last, as NUnit does it.
        private static void Call(object fixture, Type attribute)
        {
            var types = new List<Type>();
            for (var type = fixture.GetType(); type != null && type != typeof(object); type = type.BaseType) types.Add(type);
            if (attribute == typeof(SetUpAttribute)) types.Reverse();
            foreach (var type in types)
                foreach (var method in type.GetMethods(Any).Where(m => m.IsDefined(attribute, false))) Invoke(method, fixture, null);
        }

        // ---- which cases there are ----------------------------------------------------------------

        private static List<(string name, object[] values)> All(Type fixture, MethodInfo method)
        {
            var parameters = method.GetParameters();
            var written = method.GetCustomAttributes<CaseAttribute>().Select(c => (c.Name, values: Fill(parameters, c.Values))).ToList();
            foreach (var source in method.GetCustomAttributes<CaseSourceAttribute>())
                written.AddRange(((System.Collections.IEnumerable)Read(fixture, source.Name)).Cast<object[]>().Select(v => ((string)null, Fill(parameters, v))));
            if (written.Count == 0)
            {
                IEnumerable<object[]> all = new[] { new object[0] };
                foreach (var parameter in new MethodWrapper(fixture, method).GetParameters())
                {
                    var values = parameter.GetCustomAttributes<IParameterDataSource>(false).SelectMany(s => s.GetData(parameter).Cast<object>()).ToList();
                    if (values.Count == 0) throw new InvalidOperationException($"{method.Name}: no values for {parameter.ParameterInfo.Name}");
                    all = all.SelectMany(before => values.Select(v => before.Append(v).ToArray())).ToList();
                }
                written = all.Select(v => ((string)null, Fill(parameters, v))).ToList();
            }
            return written.Select(c => (c.Item1 ?? $"{method.Name}({string.Join(", ", c.values.Select(Say))})", c.values)).ToList();
        }

        private static object Read(Type type, string name)
        {
            const BindingFlags all = Any & ~BindingFlags.DeclaredOnly | BindingFlags.FlattenHierarchy;
            return type.GetField(name, all) is { } field ? field.GetValue(null) : type.GetProperty(name, all) is { } property ? property.GetValue(null) : type.GetMethod(name, all).Invoke(null, null);
        }

        private static object[] Fill(ParameterInfo[] parameters, object[] values)
        {
            var filled = new object[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                var parameter = parameters[i];
                if (parameter.IsDefined(typeof(ParamArrayAttribute)) && !(values.Length == parameters.Length && parameter.ParameterType.IsInstanceOfType(values[i])))
                {
                    var rest = Array.CreateInstance(parameter.ParameterType.GetElementType(), Math.Max(0, values.Length - i));
                    for (int k = 0; k < rest.Length; k++) rest.SetValue(Fit(values[i + k], parameter.ParameterType.GetElementType()), k);
                    filled[i] = rest;
                }
                else if (i < values.Length) filled[i] = Fit(values[i], parameter.ParameterType);
                else if (parameter.HasDefaultValue) filled[i] = parameter.DefaultValue;
                else throw new ArgumentException($"no value for {parameter.Name}");
                if (i == parameters.Length - 1 && values.Length > parameters.Length && !parameter.IsDefined(typeof(ParamArrayAttribute))) throw new ArgumentException($"{values.Length} values for {parameters.Length} parameters");
            }
            return filled;
        }

        private static object Fit(object value, Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            return value == null || type.IsInstanceOfType(value) ? value : type.IsEnum ? Enum.ToObject(type, value) : Convert.ChangeType(value, type, System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string Say(object value) => value switch
        {
            null => "null",
            string text => text,
            Array many => string.Join(" ", many.Cast<object>().Select(Say)),
            IFormattable number => number.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };
    }

    /// <summary>The cases stand in a list of this class, each as an object[].</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class CaseSourceAttribute : Attribute
    {
        public readonly string Name;
        public CaseSourceAttribute(string name) => Name = name;
    }
}
