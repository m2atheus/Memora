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
                // Reset every presentation field to the code defaults (the single source of the tuned values).
                var defaults = new BoardPieceLayout();
                layout.FindPropertyRelative("soloBaseWidth").floatValue = defaults.soloBaseWidth;
                SerializedProperty groups = layout.FindPropertyRelative("groupScales");
                groups.arraySize = defaults.groupScales.Length;
                for (int i = 0; i < defaults.groupScales.Length; i++) groups.GetArrayElementAtIndex(i).floatValue = defaults.groupScales[i];
                layout.FindPropertyRelative("usableFill").floatValue = defaults.usableFill;
                layout.FindPropertyRelative("rowSpacing").floatValue = defaults.rowSpacing;
                layout.FindPropertyRelative("pairSpacing").floatValue = defaults.pairSpacing;
                layout.FindPropertyRelative("rearRowNarrowing").floatValue = defaults.rearRowNarrowing;
                layout.FindPropertyRelative("rearRowDepth").floatValue = defaults.rearRowDepth;
                layout.FindPropertyRelative("frontRowDepth").floatValue = defaults.frontRowDepth;
                layout.FindPropertyRelative("singleRowDepth").floatValue = defaults.singleRowDepth;
                layout.FindPropertyRelative("rowArc").floatValue = defaults.rowArc;
                layout.FindPropertyRelative("soloOffset").vector2Value = defaults.soloOffset;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                SerializedProperty points = serialized.FindProperty("housePoints");
                // Surface measurements in source-image coordinates, serialized as fractions of the original image.
                float[] widths = { 240, 245, 240, 240, 230, 235, 245, 240, 245, 245, 230, 245, 245, 235, 240 };
                float[] depths = { 145, 140, 140, 145, 145, 155, 145, 145, 145, 155, 155, 145, 145, 145, 155 };
                float[] angles = { 15, 0, -12, -7, -8, 22, 0, -7, -12, 8, -25, -8, -4, 0, 14 };
                // End houses are partly covered by the signs (1, 15) or the curve edge (5, 11): shift the group inward.
                float[] offsetsX = { .12f, 0, 0, 0, -.06f, 0, 0, 0, 0, 0, .2f, 0, 0, 0, -.08f };
                for (int i = 0; i < points.arraySize; i++)
                {
                    var anchor = (RectTransform)points.GetArrayElementAtIndex(i).objectReferenceValue;
                    BoardHouseVisual surface = anchor.GetComponent<BoardHouseVisual>();
                    if (surface == null) surface = anchor.gameObject.AddComponent<BoardHouseVisual>();
                    surface.usableSize = new Vector2(widths[i] / 1672f, depths[i] / 940f);
                    surface.angle = angles[i]; surface.pieceScale = 1f; surface.centerOffset = new Vector2(offsetsX[i], 0f);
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
