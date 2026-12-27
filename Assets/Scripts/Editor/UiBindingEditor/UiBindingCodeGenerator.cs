using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace GenBall.Utils.CodeGenerator.UI.Editor
{
    /// <summary>
    /// Generates View.cs and Logic.cs C# code from scanned bindings.
    ///
    /// Injection marker mode:
    /// - Generated code is injected between START_MARKER and END_MARKER comments
    /// - Code outside markers is user-controlled and never modified
    /// - If the target file doesn't exist, a full template is created first
    /// </summary>
    public static class UiBindingCodeGenerator
    {
        public const string START_MARKER = "// ### GENERATED_BINDINGS_START ###";
        public const string END_MARKER = "// ### GENERATED_BINDINGS_END ###";

        // ── View binding code (marker region content only) ──

        public static string GenerateViewBindingCode(
            string formName,
            List<UiPrefabScanner.BindingInfo> bindings,
            UiViewBinding.ViewType viewType = UiViewBinding.ViewType.Form)
        {
            var sb = new StringBuilder();
            var included = bindings.Where(b => b.included).ToList();

            sb.AppendLine($"        private UiViewBinding _binding;");
            sb.AppendLine();

            if (included.Count == 0)
            {
                sb.AppendLine("        // (no bindings detected)");
            }
            else
            {
                foreach (var b in included)
                    sb.AppendLine($"        public {b.componentType} {b.propertyName} {{ get; private set; }}");
            }

            sb.AppendLine();
            sb.AppendLine("        private void BindControls()");
            sb.AppendLine("        {");

            if (included.Count == 0)
            {
                sb.AppendLine("            // No controls to bind");
            }
            else
            {
                sb.AppendLine("            _binding = GetComponent<UiViewBinding>();");
                int maxLen = included.Max(b => b.propertyName.Length);
                foreach (var b in included)
                {
                    var pad = new string(' ', maxLen - b.propertyName.Length);
                    sb.AppendLine(
                        $"            {b.propertyName}{pad} = _binding.GetBinding<{b.componentType}>(\"{b.propertyName}\");");
                }
            }

            sb.AppendLine("        }");

            return sb.ToString();
        }

        // ── Logic binding code (marker region content only) ──

        public static string GenerateLogicBindingCode(
            string formName,
            string prefabPath,
            string formType,
            UiViewBinding.ViewType viewType = UiViewBinding.ViewType.Form)
        {
            var sb = new StringBuilder();

            if (viewType == UiViewBinding.ViewType.Form)
            {
                sb.AppendLine($"        public override string PrefabPath =>");
                sb.AppendLine($"            \"{prefabPath}\";");
                sb.AppendLine();
                sb.AppendLine($"        public override UIFormType FormType => UIFormType.{formType};");
                sb.AppendLine();
                sb.AppendLine($"        public {formName}View View {{ get; private set; }}");
            }
            else
            {
                // Part logic: PrefabPath is for dynamic instantiation (static Parts ignore it).
                // BoundView is inherited from BusinessPartLogic<TView> — no separate View property needed.
                sb.AppendLine($"        public override string PrefabPath =>");
                sb.AppendLine($"            \"{prefabPath}\";");
            }

            return sb.ToString();
        }

        // ── File templates (created when target file doesn't exist) ──

        public static string CreateViewFileTemplate(
            string formName,
            string namespaceName,
            List<UiPrefabScanner.BindingInfo> bindings,
            string baseClass = "Yueyn.UI.UIBusinessFormBase")
        {
            var sb = new StringBuilder();
            var viewDataClassName = $"{formName}ViewData";

            // Construct generic base: UIBusinessFormBase<XxxViewData> or PartViewBase<XxxViewData>
            string shortBase;
            if (baseClass.Contains("PartViewBase"))
                shortBase = $"PartViewBase<{viewDataClassName}>";
            else
                shortBase = $"UIBusinessFormBase<{viewDataClassName}>";

            // Collect usings from bindings
            var neededUsings = new HashSet<string> { "UnityEngine", "GenBall.Utils.CodeGenerator.UI", "Yueyn.UI" };
            foreach (var b in bindings)
            {
                var ns = GetNamespace(b.fullTypeName);
                if (!string.IsNullOrEmpty(ns) && ns != "UnityEngine")
                    neededUsings.Add(ns);
            }

            foreach (var ns in neededUsings.OrderBy(n => n))
                sb.AppendLine($"using {ns};");

            sb.AppendLine();
            sb.AppendLine($"namespace {namespaceName}");
            sb.AppendLine("{");
            sb.AppendLine($"    public class {formName}View : {shortBase}");
            sb.AppendLine("    {");
            sb.AppendLine($"        {START_MARKER}");
            sb.AppendLine($"        {END_MARKER}");
            sb.AppendLine();
            sb.AppendLine("        protected override void DoBusinessStart()");
            sb.AppendLine("        {");
            sb.AppendLine("            base.DoBusinessStart();");
            sb.AppendLine("            BindControls();");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        protected override void RefreshView()");
            sb.AppendLine("        {");
            sb.AppendLine("            // TODO: 在此处实现 View 刷新逻辑");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            sb.AppendLine();

            return sb.ToString();
        }

        public static string CreateLogicFileTemplate(
            string formName,
            string namespaceName,
            string baseClass = "Yueyn.UI.BusinessFormLogic",
            UiViewBinding.ViewType viewType = UiViewBinding.ViewType.Form)
        {
            string shortBase;
            if (viewType == UiViewBinding.ViewType.Part)
                shortBase = $"BusinessPartLogic<{formName}View>";
            else
                shortBase = baseClass.Split('.').Last();

            var sb = new StringBuilder();

            if (baseClass.StartsWith("Yueyn"))
                sb.AppendLine("using Yueyn.UI;");
            sb.AppendLine();
            sb.AppendLine($"namespace {namespaceName}");
            sb.AppendLine("{");
            sb.AppendLine($"    public class {formName}Logic : {shortBase}");
            sb.AppendLine("    {");
            sb.AppendLine($"        {START_MARKER}");
            sb.AppendLine($"        {END_MARKER}");
            sb.AppendLine();

            if (viewType == UiViewBinding.ViewType.Form)
            {
                sb.AppendLine("        protected override void OnFormCreated()");
                sb.AppendLine("        {");
                sb.AppendLine("            base.OnFormCreated();");
                sb.AppendLine("        }");
                sb.AppendLine();
                sb.AppendLine("        protected override void OnFormBound(UIFormScript form)");
                sb.AppendLine("        {");
                sb.AppendLine("            base.OnFormBound(form);");
                sb.AppendLine($"            View = form.GetComponentInChildren<{formName}View>();");
                sb.AppendLine("        }");
                sb.AppendLine();
                sb.AppendLine("        protected override void OnFormUnbound(UIFormScript form)");
                sb.AppendLine("        {");
                sb.AppendLine("            View = null;");
                sb.AppendLine("            base.OnFormUnbound(form);");
                sb.AppendLine("        }");
                sb.AppendLine();
                sb.AppendLine($"        public static {formName}Logic Open()");
                sb.AppendLine("        {");
                sb.AppendLine($"            return BusinessLogicManager.Instance.CreateLogic<{formName}Logic>();");
                sb.AppendLine("        }");
            }
            else
            {
                sb.AppendLine("        protected override void OnPartCreated()");
                sb.AppendLine("        {");
                sb.AppendLine("            base.OnPartCreated();");
                sb.AppendLine("        }");
                sb.AppendLine();
                sb.AppendLine("        protected override void OnViewBound(PartViewBase view)");
                sb.AppendLine("        {");
                sb.AppendLine("            base.OnViewBound(view);");
                sb.AppendLine("            // Use BoundView (typed via generic) to access the PartView");
                sb.AppendLine("        }");
                sb.AppendLine();
                sb.AppendLine("        protected override void OnViewUnbound(PartViewBase view)");
                sb.AppendLine("        {");
                sb.AppendLine("            base.OnViewUnbound(view);");
                sb.AppendLine("        }");
                sb.AppendLine();
                sb.AppendLine($"        public static {formName}Logic Create({formName}View partView)");
                sb.AppendLine("        {");
                sb.AppendLine($"            return BusinessLogicManager.Instance.CreateLogic<{formName}Logic>(");
                sb.AppendLine($"                p => p.ParentTransform = partView.transform);");
                sb.AppendLine("        }");
            }

            sb.AppendLine();
            sb.AppendLine("        // 在此处添加业务逻辑...");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            sb.AppendLine();

            return sb.ToString();
        }

        public static string CreateViewDataTemplate(
            string formName,
            string namespaceName)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"namespace {namespaceName}");
            sb.AppendLine("{");
            sb.AppendLine($"    public class {formName}ViewData");
            sb.AppendLine("    {");
            sb.AppendLine("        // TODO: 在此处定义 View 数据字段");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            sb.AppendLine();
            return sb.ToString();
        }

        // ── File injection ──

        private static (int start, int end) Markers(string path, string content)
        {
            var start = content.IndexOf(START_MARKER, StringComparison.Ordinal);
            var end = content.IndexOf(END_MARKER, StringComparison.Ordinal);
            if (start < 0 || end <= start || start != content.LastIndexOf(START_MARKER, StringComparison.Ordinal)
                || end != content.LastIndexOf(END_MARKER, StringComparison.Ordinal))
                throw new InvalidDataException($"{path} 需要按顺序保留一对生成标记。请先恢复以下两行，再生成。\n{START_MARKER}\n{END_MARKER}");
            return (start, end);
        }

        internal static string Preview(string output, string name, string ns,
            List<UiPrefabScanner.BindingInfo> bindings, bool view, bool logic)
        {
            static bool Identifier(string value) => !string.IsNullOrEmpty(value)
                && (char.IsLetter(value[0]) || value[0] == '_') && value.All(c => char.IsLetterOrDigit(c) || c == '_');
            if (!view && !logic) throw new ArgumentException("请至少选择一个生成目标。");
            if (!Identifier(name) || string.IsNullOrWhiteSpace(ns) || !ns.Split('.').All(Identifier))
                throw new ArgumentException("请检查界面名和命名空间。每段以字母或下划线开头，只能包含字母、数字和下划线。");
            var root = Path.GetFullPath(Application.dataPath);
            var dir = Path.GetFullPath(output);
            if (!dir.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(dir, root, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("输出目录必须位于本项目的 Assets 内。");
            if (view)
            {
                var used = new HashSet<string>();
                foreach (var b in bindings.Where(b => b.included))
                {
                    if (!Identifier(b.propertyName) || !used.Add(b.propertyName))
                        throw new ArgumentException($"绑定名「{b.propertyName}」重复或不合法，请重命名 {b.childPath} 后重新扫描。");
                }
            }
            var lines = new List<string>();
            void Inspect(string file, bool template = false)
            {
                var path = Path.Combine(output, file);
                if (!File.Exists(path)) lines.Add("新建    " + file);
                else if (template) lines.Add("保留    " + file);
                else
                {
                    Markers(path, File.ReadAllText(path));
                    lines.Add("仅更新标记内代码    " + file);
                }
            }
            if (view) { Inspect(GetViewFileName(name)); Inspect(GetViewDataFileName(name), true); }
            if (logic) Inspect(GetLogicFileName(name));
            return output + "\n\n" + string.Join("\n", lines);
        }

        public static void InjectOrCreateFile(
            string filePath,
            string bindingCode,
            Action<string> createTemplate)
        {
            if (!File.Exists(filePath)) createTemplate(filePath);
            var content = File.ReadAllText(filePath, Encoding.UTF8);
            var (start, end) = Markers(filePath, content);
            var newline = content.Contains("\r\n") ? "\r\n" : "\n";
            var code = bindingCode.Replace("\r\n", "\n").TrimEnd().Replace("\n", newline);
            var updated = content.Substring(0, start + START_MARKER.Length) + newline
                          + code + newline + "        " + content.Substring(end);
            if (updated != content) File.WriteAllText(filePath, updated, Encoding.UTF8);
        }

        // ── File name helpers ──

        public static string GetViewFileName(string formName) => $"{formName}View.cs";
        public static string GetLogicFileName(string formName) => $"{formName}Logic.cs";
        public static string GetViewDataFileName(string formName) => $"{formName}ViewData.cs";

        // ── Generate All ──

        public static void GenerateAll(
            UiPrefabScanner.ScanResult scanResult,
            string formName,
            string formType,
            string outputDir,
            string namespaceName = "GenBall.UI",
            string viewBaseClass = "Yueyn.UI.UIBusinessFormBase",
            string logicBaseClass = "Yueyn.UI.BusinessFormLogic",
            UiViewBinding.ViewType viewType = UiViewBinding.ViewType.Form,
            bool force = false)
        {
            Preview(outputDir, formName, namespaceName, scanResult.bindings, true,
                viewType != UiViewBinding.ViewType.Part || !string.IsNullOrEmpty(logicBaseClass));
            if (!Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            var sb = new StringBuilder();

            // ── View file ──
            var viewBindingCode = GenerateViewBindingCode(formName, scanResult.bindings, viewType);
            var viewPath = Path.Combine(outputDir, GetViewFileName(formName));

            InjectOrCreateFile(viewPath, viewBindingCode, path =>
            {
                var template = CreateViewFileTemplate(formName, namespaceName, scanResult.bindings, viewBaseClass);
                File.WriteAllText(path, template, Encoding.UTF8);
                Debug.Log($"[UiCodeGenerator] Created View template: {path}");
            });
            sb.AppendLine($"View:  {viewPath}");

            // ── Logic file ──
            if (!(viewType == UiViewBinding.ViewType.Part && string.IsNullOrEmpty(logicBaseClass)))
            {
                var logicBindingCode = GenerateLogicBindingCode(formName, scanResult.prefabPath, formType, viewType);
                var logicPath = Path.Combine(outputDir, GetLogicFileName(formName));

                InjectOrCreateFile(logicPath, logicBindingCode, path =>
                {
                    var template = CreateLogicFileTemplate(formName, namespaceName, logicBaseClass, viewType);
                    File.WriteAllText(path, template, Encoding.UTF8);
                    Debug.Log($"[UiCodeGenerator] Created Logic template: {path}");
                });
                sb.AppendLine($"Logic: {logicPath}");
            }

            // ── ViewData template (once) ──
            if (viewType == UiViewBinding.ViewType.Form || viewType == UiViewBinding.ViewType.Part)
            {
                var viewDataPath = Path.Combine(outputDir, GetViewDataFileName(formName));
                if (!File.Exists(viewDataPath))
                {
                    var template = CreateViewDataTemplate(formName, namespaceName);
                    File.WriteAllText(viewDataPath, template, Encoding.UTF8);
                    sb.AppendLine($"ViewData: {viewDataPath} (template)");
                }
            }

            AssetDatabase.Refresh();

            Debug.Log($"[UiCodeGenerator] Generated for {formName}:\n{sb}");
        }

        // ── Prefab component auto-fix ──

        /// <summary>
        /// Ensure the prefab root has the required components.
        /// Forms get UIFormScript + UiViewBinding; Parts only get UiViewBinding.
        /// </summary>
        public static void EnsurePrefabComponents(GameObject prefabRoot, string formTypeStr,
            UiViewBinding.ViewType viewType = UiViewBinding.ViewType.Form)
        {
            bool modified = false;

            // UIFormScript is only needed for Forms; Parts are managed by their parent Form
            if (viewType != UiViewBinding.ViewType.Part)
            {
                if (prefabRoot.GetComponent<Yueyn.UI.UIFormScript>() == null)
                {
                    prefabRoot.AddComponent<Yueyn.UI.UIFormScript>();
                    modified = true;
                    Debug.Log($"[UiCodeGenerator] Added UIFormScript to prefab root.");
                }
            }

            var binding = prefabRoot.GetComponent<GenBall.Utils.CodeGenerator.UI.UiViewBinding>();
            if (binding == null)
            {
                binding = prefabRoot.AddComponent<GenBall.Utils.CodeGenerator.UI.UiViewBinding>();
                modified = true;
                Debug.Log($"[UiCodeGenerator] Added UiViewBinding to prefab root.");
            }

            if (modified)
            {
                EditorUtility.SetDirty(prefabRoot);
                AssetDatabase.SaveAssets();
            }
        }

        // ── Helpers ──

        private static string GetNamespace(string fullTypeName)
        {
            var lastDot = fullTypeName.LastIndexOf('.');
            if (lastDot <= 0) return "";
            return fullTypeName.Substring(0, lastDot);
        }
    }
}
