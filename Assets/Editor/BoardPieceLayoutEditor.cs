using System;
using System.IO;
using System.Linq;
using Memora.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memora.Editor
{
    public static class BoardPieceLayoutEditor
    {
        [MenuItem("Memora/Ajustar apresentação das peças")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Saia do Play Mode antes de aplicar.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Salve a cena aberta antes de aplicar.");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/BoardGameplay.unity");
                BoardPathView view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BoardPathView>(true)).Single();
                var serialized = new SerializedObject(view);
                SerializedProperty layout = serialized.FindProperty("pieceLayout");
                layout.FindPropertyRelative("soloBaseWidth").floatValue = .45f;
                float[] scales = { 1f, .95f, .88f, .82f, .76f, .72f };
                SerializedProperty groups = layout.FindPropertyRelative("groupScales");
                groups.arraySize = scales.Length;
                for (int i = 0; i < scales.Length; i++) groups.GetArrayElementAtIndex(i).floatValue = scales[i];
                serialized.ApplyModifiedPropertiesWithoutUndo();
                SerializedProperty points = serialized.FindProperty("housePoints");
                // Surface measurements in source-image coordinates, serialized as fractions of the original image.
                float[] widths = { 240, 245, 240, 240, 230, 235, 245, 240, 245, 245, 230, 245, 245, 235, 240 };
                float[] depths = { 145, 140, 140, 145, 145, 155, 145, 145, 145, 155, 155, 145, 145, 145, 155 };
                float[] angles = { 15, 0, -12, -7, -8, 22, 0, -7, -12, 8, -25, -8, -4, 0, 14 };
                for (int i = 0; i < points.arraySize; i++)
                {
                    var anchor = (RectTransform)points.GetArrayElementAtIndex(i).objectReferenceValue;
                    BoardHouseVisual surface = anchor.GetComponent<BoardHouseVisual>();
                    if (surface == null) surface = anchor.gameObject.AddComponent<BoardHouseVisual>();
                    surface.usableSize = new Vector2(widths[i] / 1672f, depths[i] / 940f);
                    surface.angle = angles[i]; surface.pieceScale = 1f; surface.centerOffset = Vector2.zero;
                    EditorUtility.SetDirty(surface);
                }
                EditorUtility.SetDirty(view);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                File.WriteAllText("Library/MemoraGameplay.status", "SUCCESS Piece layout applied to existing BoardGameplay scene only");
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(previous); }
        }
    }
}
