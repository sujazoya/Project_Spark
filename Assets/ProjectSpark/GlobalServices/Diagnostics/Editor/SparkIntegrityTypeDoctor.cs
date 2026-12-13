using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

internal static class SparkIntegrityTypeDoctor
{
    [MenuItem("Project Spark/Global Services/Integrity Type Doctor")]
    private static void Inspect()
    {
        const string expected =
            "Google.Play.Integrity.StandardIntegrityManagerV2";

        bool assemblyFound = false;
        bool typeFound = false;

        foreach (Assembly assembly in
                 AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.GetName().Name != "Google.Play.Integrity")
                continue;

            assemblyFound = true;

            Debug.Log("[Integrity Doctor] Assembly: " +
                      assembly.FullName);

            try
            {
                Type type = assembly.GetType(expected, false);

                if (type != null)
                {
                    typeFound = true;
                    Debug.Log("[Integrity Doctor] PASS: " +
                              type.FullName);
                }

                foreach (Type candidate in assembly.GetTypes())
                {
                    if (candidate.Name.IndexOf(
                        "IntegrityManager",
                        StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Debug.Log("[Integrity Doctor] Available: " +
                                  candidate.FullName);
                    }
                }
            }
            catch (ReflectionTypeLoadException ex)
            {
                Debug.LogError(ex.ToString());

                foreach (Exception error in ex.LoaderExceptions)
                {
                    if (error != null)
                        Debug.LogError(error.ToString());
                }
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.ToString());
            }
        }

        Debug.Log("[Integrity Doctor] Assembly found: " +
                  assemblyFound);

        Debug.Log("[Integrity Doctor] V2 type found: " +
                  typeFound);

        Debug.Log("[Integrity Doctor] No SDK initialized.");
    }
}
