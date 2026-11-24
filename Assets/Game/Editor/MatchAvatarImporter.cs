using System;
using System.IO;
using System.Linq;
using ColdHer.Core;
using UnityEditor;
using UnityEngine;

namespace ColdHer.Editor
{
    public static class MatchAvatarImporter
    {
        private const string SourceFolder = "Assets/Game/Characters";
        private const string ResourceFolder = "Assets/Game/Resources/TabletopAvatars";
        private const string ImportSession = "ColdHer.MatchAvatars.PendingImport";
        private static double _started;
        private static bool _retried;

        [MenuItem("冰冷的她/5. 导入并校验牌桌角色池")]
        public static void ImportAndVerify()
        {
            foreach (var model in MatchAvatarCatalog.All)
            {
                if (File.Exists(SourcePath(model, ".vrm"))) continue;
                Finish(false, "缺少角色源文件：" + model.AssetName);
                return;
            }
            _started = EditorApplication.timeSinceStartup;
            _retried = false;
            SessionState.SetBool(ImportSession, true);
            Debug.Log("MATCH_AVATARS 导入任务开始");
            if (MatchAvatarCatalog.All.All(model => AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath(model, ".prefab")) != null))
            {
                PollImport();
                if (!SessionState.GetBool(ImportSession, false)) return;
            }
            AttachPoll();
            AssetDatabase.Refresh();
        }

        [InitializeOnLoadMethod]
        private static void ResumeImportAfterReload()
        {
            if (!SessionState.GetBool(ImportSession, false)) return;
            _started = EditorApplication.timeSinceStartup;
            _retried = false;
            AttachPoll();
        }

        private static void AttachPoll()
        {
            EditorApplication.update -= PollImport;
            EditorApplication.update += PollImport;
        }

        private static string SourcePath(MatchAvatarDefinition model, string extension) =>
            SourceFolder + "/" + model.AssetName + extension;

        private static void PollImport()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            double elapsed = EditorApplication.timeSinceStartup - _started;
            var pending = MatchAvatarCatalog.All.Where(model =>
                AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath(model, ".prefab")) == null).ToArray();
            if (pending.Length > 0)
            {
                if (elapsed > 150)
                {
                    Finish(false, "未生成的人形预制体：" + string.Join("、", pending.Select(model => model.DisplayName)));
                    return;
                }
                if (elapsed > 5 && !_retried)
                {
                    _retried = true;
                    foreach (var model in pending) AssetDatabase.ImportAsset(SourcePath(model, ".vrm"), ImportAssetOptions.ForceUpdate);
                }
                return;
            }
            EditorApplication.update -= PollImport;
            try
            {
                if (!AssetDatabase.IsValidFolder(ResourceFolder))
                    AssetDatabase.CreateFolder("Assets/Game/Resources", "TabletopAvatars");
                foreach (var model in MatchAvatarCatalog.All) UpdateVariant(model);
                AssetDatabase.SaveAssets();
                Finish(true, $"MATCH_AVATARS {MatchAvatarCatalog.All.Count}/{MatchAvatarCatalog.All.Count}");
            }
            catch (Exception ex) { Finish(false, ex.ToString()); }
        }

        private static void UpdateVariant(MatchAvatarDefinition model)
        {
            string source = SourcePath(model, ".prefab");
            string target = ResourceFolder + "/" + model.Id + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(source);
            var animator = prefab.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman
                || prefab.GetComponentsInChildren<Renderer>(true).Length == 0)
                throw new InvalidOperationException("无效的人形模型：" + source);
            var instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (instance == null) throw new InvalidOperationException("无法实例化：" + source);
            try
            {
                var audition = instance.GetComponentInChildren<Animator>(true);
                foreach (var bone in new[] { HumanBodyBones.Head, HumanBodyBones.Hips, HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                    if (audition.GetBoneTransform(bone) == null)
                        throw new InvalidOperationException($"缺少骨骼：{model.DisplayName} / {bone}");
                instance.name = model.DisplayName;
                if (PrefabUtility.SaveAsPrefabAsset(instance, target) == null)
                    throw new InvalidOperationException("无法保存牌桌资源：" + target);
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }

        private static void Finish(bool success, string message)
        {
            EditorApplication.update -= PollImport;
            SessionState.EraseBool(ImportSession);
            if (success) Debug.Log(message);
            else Debug.LogError("[角色池] " + message);
            if (Application.isBatchMode) EditorApplication.Exit(success ? 0 : 1);
        }
    }
}
