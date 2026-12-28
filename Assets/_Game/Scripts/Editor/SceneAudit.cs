using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Walks every component in a scene and reports serialised references that point at nothing,
    /// so a broken wire is found before Play rather than during it.
    /// </summary>
    public static class SceneAudit
    {
        /// <summary>Batchmode entry: runs the audit and quits (Run alone leaves the editor waiting).</summary>
        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        [MenuItem("Candy Kart/Audit Scenes", priority = 300)]
        public static void Run()
        {
            var report = new StringBuilder();
            int problems = 0;

            foreach (string path in new[] { "Assets/_Game/Scenes/Boot.unity", "Assets/_Game/Scenes/Game.unity" })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int components = 0, missing = 0, nulls = 0;

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Component component in root.GetComponentsInChildren<Component>(true))
                    {
                        components++;
                        if (component == null)
                        {
                            missing++;
                            report.AppendLine($"  MISSING SCRIPT somewhere under {root.name}");
                            continue;
                        }

                        if (component.GetType().Namespace == null ||
                            !component.GetType().Namespace.StartsWith("CandyKart"))
                            continue;

                        var so = new SerializedObject(component);
                        SerializedProperty p = so.GetIterator();
                        while (p.NextVisible(true))
                        {
                            if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                            if (p.objectReferenceValue != null) continue;
                            if (p.objectReferenceInstanceIDValue != 0)
                            {
                                missing++;
                                report.AppendLine($"  BROKEN {Path(component)}.{p.propertyPath}");
                                continue;
                            }
                            nulls++;
                            report.AppendLine($"  empty  {Path(component)}.{p.propertyPath}");
                        }
                    }
                }

                report.Insert(0, $"{path}: {components} components, {missing} broken, {nulls} empty\n");
                problems += missing;
            }

            Debug.Log("Candy Kart scene audit\n" + report);
            if (problems > 0) Debug.LogError($"Candy Kart audit: {problems} broken references");
        }

        private static string Path(Component c)
        {
            string p = c.GetType().Name;
            Transform t = c.transform;
            while (t != null) { p = t.name + "/" + p; t = t.parent; }
            return p;
        }
    }
}
