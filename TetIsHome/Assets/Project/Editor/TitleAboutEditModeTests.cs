using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class TitleAboutEditModeTests
{
    GameObject root, eventRoot;
    TitleAboutUI about;
    int menus, closeFrame, callbacks;
    static FieldInfo UI(string name) => typeof(UIState).GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
    [SetUp] public void Setup()
    {
        menus = (int)UI("openMenus").GetValue(null); closeFrame = (int)UI("lastCloseFrame").GetValue(null);
        callbacks = 0;
        root = new GameObject("About test canvas", typeof(RectTransform), typeof(Canvas));
        if (EventSystem.current == null)
        {
            eventRoot = new GameObject("About test events", typeof(EventSystem));
            // Runtime-only OnEnable is not dispatched synchronously by Edit Mode fixtures.
            typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(eventRoot.GetComponent<EventSystem>(), null);
            EventSystem.current = eventRoot.GetComponent<EventSystem>();
        }
        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Project/Art/UI/Fonts/Philosopher-Bold.ttf");
        about = TitleAboutUI.Create(root.transform, font, () => callbacks++);
    }
    [TearDown] public void Cleanup()
    {
        UnityEngine.Object.DestroyImmediate(root);
        if (eventRoot != null)
        {
            typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(eventRoot.GetComponent<EventSystem>(), null);
            UnityEngine.Object.DestroyImmediate(eventRoot);
        }
        UI("openMenus").SetValue(null, menus); UI("lastCloseFrame").SetValue(null, closeFrame);
    }
    [TestCase("Member_01", "2312647", "Lê Anh Khoa")]
    [TestCase("Member_02", "2314288", "Trần Thị Phương Trang")]
    [TestCase("Member_03", "2312663", "Đỗ Đặng Diệu Linh")]
    public void StudentInformationMatchesRequestedContent(string row, string id, string fullName)
    {
        var member = about.transform.Find("AboutCard/" + row);
        Assert.That(member.Find("FullName").GetComponent<Text>().text, Is.EqualTo(fullName));
        Assert.That(member.Find("StudentId").GetComponent<Text>().text, Is.EqualTo(id));
    }
    [Test] public void OpenCloseIsIdempotentAndBalancesModalState()
    {
        Assert.That(about.IsOpen, Is.False); about.Open(); about.Open();
        Assert.That((int)UI("openMenus").GetValue(null), Is.EqualTo(menus + 1));
        Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(about.BackButton.gameObject));
        about.Close(); about.Close();
        Assert.That(about.IsOpen, Is.False); Assert.That(callbacks, Is.EqualTo(1));
        Assert.That((int)UI("openMenus").GetValue(null), Is.EqualTo(menus));
    }
    [Test] public void BackAndCancelCloseWithoutDuplicatingUI()
    {
        int children = about.GetComponentsInChildren<Transform>(true).Length;
        about.Open(); about.BackButton.onClick.Invoke(); about.Open();
        var cancel = new BaseEventData(EventSystem.current); about.OnCancel(cancel);
        Assert.That(cancel.used); Assert.That(callbacks, Is.EqualTo(2));
        Assert.That(about.GetComponentsInChildren<Transform>(true).Length, Is.EqualTo(children));
    }
    [Test] public void NamesFitAndDecorativeTextDoesNotBlockClicks()
    {
        foreach (var text in about.GetComponentsInChildren<Text>(true))
        {
            Assert.That(text.raycastTarget, Is.False);
            if (text.name != "FullName" && text.name != "StudentId") continue;
            text.font.RequestCharactersInTexture(text.text, text.fontSize);
            Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width), text.text);
            foreach (char character in text.text) Assert.That(text.font.HasCharacter(character), Is.True, "Missing glyph: " + character);
        }
    }
}
