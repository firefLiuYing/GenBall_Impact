using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace GenBall.Utils.CodeGenerator.UI.Editor
{
    public class UiGenerationTests
    {
        [Test]
        public void Preview_RejectsInvalidNamesAndDuplicateControls_WithoutWriting()
        {
            var bindings = new List<UiPrefabScanner.BindingInfo>();
            Assert.Throws<ArgumentException>(() => UiBindingCodeGenerator.Preview("Assets", "../X", "Demo", bindings, true, true));
            Assert.Throws<ArgumentException>(() => UiBindingCodeGenerator.Preview("Assets/../../", "X", "Demo", bindings, true, true));
            bindings.Add(new UiPrefabScanner.BindingInfo { propertyName = "BtnGo" });
            bindings.Add(new UiPrefabScanner.BindingInfo { propertyName = "BtnGo" });
            Assert.Throws<ArgumentException>(() => UiBindingCodeGenerator.Preview("Assets", "X", "Demo", bindings, true, true));
            bindings[1].included = false;
            var plan = UiBindingCodeGenerator.Preview("Assets", "X", "Demo", bindings, true, false);
            StringAssert.Contains("XView.cs", plan);
            StringAssert.DoesNotContain("XLogic.cs", plan);
        }

        [Test]
        public void Injection_RejectsAmbiguousMarkers_AndPreservesHandwrittenCode()
        {
            var path = Path.GetTempFileName();
            try
            {
                var start = UiBindingCodeGenerator.START_MARKER;
                var end = UiBindingCodeGenerator.END_MARKER;
                var valid = $"// top\n{start}\nold\n        {end}\n// bottom";
                foreach (var broken in new[] { "// no markers", valid + "\n" + start, end + "\n" + start })
                {
                    File.WriteAllText(path, broken);
                    Assert.Throws<InvalidDataException>(() => UiBindingCodeGenerator.InjectOrCreateFile(path, "new", null));
                    Assert.AreEqual(broken, File.ReadAllText(path));
                }
                File.WriteAllText(path, valid);
                UiBindingCodeGenerator.InjectOrCreateFile(path, "new", null);
                Assert.AreEqual(valid.Replace("old", "new"), File.ReadAllText(path));
            }
            finally { File.Delete(path); }
        }
    }
}
