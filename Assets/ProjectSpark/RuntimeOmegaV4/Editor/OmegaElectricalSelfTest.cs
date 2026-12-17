using System;
using System.Collections.Generic;
using System.Reflection;
using ProjectSpark.Electrical;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.RuntimeOmega.Editor
{
    internal static class OmegaElectricalSelfTest
    {
        private static void Require(bool value, string name)
        {
            if (!value) throw new InvalidOperationException(name);
        }

        [MenuItem("Tools/Project Spark/Runtime Omega V4/01 Run electrical workspace self-test")]
        private static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before running this isolated test.");

            var preview = EditorSceneManager.NewPreviewScene();
            SparkElectricalSolverRegistry registry = null;
            try
            {
                var go = new GameObject("Omega isolated numerical test");
                go.SetActive(false);
                SceneManager.MoveGameObjectToScene(go, preview);
                var solver = go.AddComponent<SparkElectricalSolver>();
                var method = typeof(SparkElectricalSolver).GetMethod("SolveMatrix",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Require(method != null, "matrix method not found");
                var field = typeof(SparkElectricalSolver).GetField("omegaMatrixScratch",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Require(field != null, "workspace field not found");

                var a = new double[,] {{0, 2}, {1, 3}};
                var b = new double[] {4, 7};
                var args = new object[] {a, b, null};
                Require((bool)method.Invoke(solver, args), "pivoted solve");
                var first = (double[])args[2];
                Require(Math.Abs(first[0]-1) < 1e-10 && Math.Abs(first[1]-2) < 1e-10, "first result");
                var workspace = field.GetValue(solver);
                Require(workspace != null, "workspace allocated");
                Require(a[0,0]==0 && a[0,1]==2 && a[1,0]==1 && a[1,1]==3 && b[0]==4 && b[1]==7, "inputs unchanged");
                args = new object[] {new double[,] {{2,0},{0,4}}, new double[] {10,12}, null};
                Require((bool)method.Invoke(solver,args), "second solve");
                var second = (double[])args[2];
                Require(second[0]==5 && second[1]==3 && first[0]==1 && first[1]==2, "independent results");
                Require(ReferenceEquals(workspace,field.GetValue(solver)), "workspace reused");
                args = new object[] {new double[,] {{1,1},{2,2}}, new double[] {1,2}, null};
                Require(!(bool)method.Invoke(solver,args), "singular rejected");
                args = new object[] {new double[,] {{double.NaN}}, new double[] {1}, null};
                Require(!(bool)method.Invoke(solver,args), "nonfinite rejected");
                args = new object[] {new double[,] {{2}}, new double[] {8}, null};
                Require((bool)method.Invoke(solver,args) && ((double[])args[2])[0]==4, "dimension changed");
                args = new object[] {new double[,] {{2,0},{0,4}}, new double[] {10,12}, null};
                Require((bool)method.Invoke(solver,args), "recovery after resize and failures");

                registry = ScriptableObject.CreateInstance<SparkElectricalSolverRegistry>();
                var graph = new SparkElectricalNetworkGraph(3,null,null,null);
                var context = new SparkElectricalSolveContext(graph,0,registry,
                    Array.Empty<SparkElectricalComponent>(),new Dictionary<SparkElectricalComponent,bool>(),
                    new Dictionary<SparkElectricalComponent,float>(),false,0.02f,0.001f,1e9f);
                context.InitializeMatrix();
                var m = context.Matrix;
                var rhs = context.RightHandSide;
                m[1,0]=123; rhs[1]=456;
                var reset = typeof(SparkElectricalSolveContext).GetMethod("ResetMatrixForIteration",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Require(reset != null,"reset method found");
                reset.Invoke(context,null);
                Require(ReferenceEquals(m,context.Matrix) && ReferenceEquals(rhs,context.RightHandSide), "context reuse");
                Require(m[1,0]==0 && rhs[1]==0,"context cleared");
                context.InitializeMatrix();
                Require(!ReferenceEquals(m,context.Matrix) && !ReferenceEquals(rhs,context.RightHandSide),"public fresh-array behavior retained");
                Debug.Log("[SparkRuntimeOmegaV4] SELF_TEST PASS pivot, reuse, independent results, singular/nonfinite rejection, resize, reset, public contract");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                if (registry) UnityEngine.Object.DestroyImmediate(registry);
            }
        }
    }
}
