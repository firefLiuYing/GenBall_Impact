using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Yueyn.Resource;

namespace GenBall.Procedure.Tests
{
    public class SceneResourceTests
    {
        private sealed class FakeHelper : IResourceHelper
        {
            public GameObject Prefab;
            public int Loads;
            public readonly List<string> Released = new();
            public T LoadSync<T>(string path) where T : UnityEngine.Object
            {
                Loads++;
                return Prefab as T;
            }
            public void Unload(string path, bool unloadAllLoadedObjects = false) => Released.Add(path);
            public void Load(string path, Action<object> ok, Action<string> fail) => throw new NotSupportedException();
            public void Load(string path, Action<object> ok, Action<string> fail, Action<float> progress) => throw new NotSupportedException();
        }

        [Test]
        public void SceneOwnership_ReusesOneLoad_RetriesFailure_AndReleasesOnHelperChange()
        {
            var manager = new CResourceManager();
            var helper = new FakeHelper();
            manager.SetHelper(helper);
            try
            {
                Assert.IsNull(manager.LoadForScene<GameObject>("enemy"));
                helper.Prefab = new GameObject("Template");
                for (int n = 0; n < 14; n++)
                    Assert.AreSame(helper.Prefab, manager.LoadForScene<GameObject>("enemy"));
                Assert.AreEqual(2, helper.Loads);
                manager.LoadForScene<GameObject>("player");
                Assert.That(helper.Released, Is.Empty);
                Assert.AreSame(helper.Prefab, manager.LoadForScene<GameObject>("enemy"));
                Assert.AreEqual(3, helper.Loads);
                manager.SetHelper(null);
                CollectionAssert.AreEquivalent(new[] { "enemy", "player" }, helper.Released);
            }
            finally
            {
                manager.SetHelper(null);
                if (helper.Prefab) UnityEngine.Object.DestroyImmediate(helper.Prefab);
            }
        }
    }
}
