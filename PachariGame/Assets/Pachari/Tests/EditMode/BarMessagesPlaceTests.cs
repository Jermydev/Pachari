using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The small messages take their width from the bottom bar on the page of a fight, and give it back on every other page.</summary>
    public class BarMessagesPlaceTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string Bar = "item-toast-stack--bar";
        private GameObject host;
        private MainScreenController screen;
        private VisualElement stack;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("screen");
            host.SetActive(false);
            screen = host.AddComponent<MainScreenController>();
            stack = new VisualElement();
            Set("itemToastStack", stack);
            Set("barRoom", 640f);
            Set("barRight", 200f);
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(host);

        private static FieldInfo Field(string name) => typeof(MainScreenController).GetField(name, Hidden);
        private void Set(string name, object value) => Field(name).SetValue(screen, value);
        private void Fold() => typeof(MainScreenController).GetMethod("FoldSmallMessages", Hidden).Invoke(screen, null);
        private IList Messages => (IList)Field("itemToastOrder").GetValue(screen);

        private void Tell()
        {
            var type = typeof(MainScreenController).GetNestedType("ItemToastState", BindingFlags.NonPublic);
            var message = Activator.CreateInstance(type);
            var root = new VisualElement();
            type.GetField("Root").SetValue(message, root);
            stack.Add(root);
            Messages.Add(message);
        }

        private void AllEnd()
        {
            Messages.Clear();
            stack.Clear();
        }

        [Test]
        public void TheWidthOfTheBarIsGivenBackOnAnotherPage()
        {
            stack.AddToClassList(Bar);
            Tell();
            Fold();
            Assert.AreEqual(640f, stack.style.width.value.value);
            stack.RemoveFromClassList(Bar);
            Fold();
            Assert.AreEqual(StyleKeyword.Null, stack.style.width.keyword);
            Assert.AreEqual(StyleKeyword.Null, stack.style.right.keyword);
        }

        [Test]
        public void AlsoWhenAllMessagesEndedInOneMoment()
        {
            // Four things from one chest end together, while "and 1 more" still stands there.
            stack.AddToClassList(Bar);
            Tell();
            Fold();
            Set("moreMessagesCount", 1);
            AllEnd();
            Fold();
            stack.RemoveFromClassList(Bar);
            Tell();
            Fold();
            Assert.AreEqual(StyleKeyword.Null, stack.style.width.keyword, "the next message on another page lies where it belongs");
            Assert.AreEqual(StyleKeyword.Null, stack.style.right.keyword);
        }
    }
}
