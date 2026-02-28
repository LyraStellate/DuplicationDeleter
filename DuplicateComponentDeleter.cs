#if UNITY_EDITOR

using UnityEngine;
using UnityEditor;
using System.Collections.Generic;


namespace Lyra.Editor{
    public class DuplicateComponentDeleter : EditorWindow{
        private GameObject targetObject;

        [MenuItem("Tools/Lyra/Duplicate Component Deleter")]
        public static void ShowWindow(){
            GetWindow<DuplicateComponentDeleter>("Duplicate Deleter");
        }

        [MenuItem("GameObject/Lyra/Remove Duplicate Components", false, 40)]
        private static void RemoveDuplicatesContext(MenuCommand menuCommand){
            GameObject selected = menuCommand.context as GameObject;
            if (selected != null)
            {
                RemoveDuplicates(selected);
            }
        }

        private void OnGUI(){
            GUILayout.Label("Remove Duplicate Components", EditorStyles.boldLabel);
            
            EditorGUILayout.HelpBox("指定したオブジェクトとその子オブジェクトにある、パラメータが完全に一致する重複コンポーネントを削除します。\n実行後はUndo(Ctrl+Z)で元に戻せます。", MessageType.Info);

            targetObject = (GameObject)EditorGUILayout.ObjectField("Target Object", targetObject, typeof(GameObject), true);

            GUI.enabled = targetObject != null;
            if (GUILayout.Button("Delete Duplicates", GUILayout.Height(30))){
                RemoveDuplicates(targetObject);
            }
            GUI.enabled = true;
        }

        private static void RemoveDuplicates(GameObject rootObj){
            if (rootObj == null) return;

            // 「指定したオブジェクトを含む、ルート下全てのオブジェクト」を走査
            Transform[] allTransforms = rootObj.GetComponentsInChildren<Transform>(true);
            int totalRemoved = 0;
            int processedObjects = 0;

            // Undo用のグループを作成
            Undo.SetCurrentGroupName("Delete Duplicate Components");
            int undoGroup = Undo.GetCurrentGroup();

            for (int i = 0; i < allTransforms.Length; i++){
                GameObject currentGO = allTransforms[i].gameObject;
                int removed = ProcessGameObject(currentGO);
                if (removed > 0){
                    totalRemoved += removed;
                    processedObjects++;
                }
            }

            // 操作履歴を1つにまとめる
            Undo.CollapseUndoOperations(undoGroup);
            
            Debug.Log($"[Duplicate Deleter] 処理完了: {processedObjects}個のオブジェクトから計{totalRemoved}個の重複コンポーネントを削除しました（対象ルート: {rootObj.name}）。");
            
            if (totalRemoved > 0){
                EditorUtility.DisplayDialog("重複コンポーネント削除 完了", $"{processedObjects}個のオブジェクトから\n計 {totalRemoved} 個の重複コンポーネントをプレハブ/シーンから削除しました！\n\n※Ctrl+Zで元に戻せます。", "OK");
            }
            else{
                EditorUtility.DisplayDialog("重複コンポーネント削除", "重複しているコンポーネントは見つかりませんでした。", "OK");
            }
        }

        private static int ProcessGameObject(GameObject go){
            int removeCount = 0;
            Component[] components = go.GetComponents<Component>();
            List<Component> keptComponents = new List<Component>();

            foreach (var comp in components){
                // Nullコンポーネント（Missing Scriptなど）やTransformは削除と判定の対象外
                if (comp == null || comp is Transform){
                    if (comp != null) keptComponents.Add(comp);
                    continue;
                }

                bool isDuplicate = false;
                foreach (var kept in keptComponents){
                    // 型が同じで、パラメータも完全に同一のコンポーネントがあれば重複とみなす
                    if (kept.GetType() == comp.GetType() && AreComponentsEqual(kept, comp)){
                        isDuplicate = true;
                        break;
                    }
                }

                if (isDuplicate){
                    // Undoシステム経由でコンポーネントを削除
                    Undo.DestroyObjectImmediate(comp);
                    removeCount++;
                }
                else{
                    keptComponents.Add(comp);
                }
            }

            return removeCount;
        }

        private static bool AreComponentsEqual(Component a, Component b){
            using (SerializedObject soA = new SerializedObject(a))
            using (SerializedObject soB = new SerializedObject(b)){
                SerializedProperty propA = soA.GetIterator();
                SerializedProperty propB = soB.GetIterator();

                bool hasA = propA.Next(true);
                bool hasB = propB.Next(true);

                while (hasA && hasB){
                    // プロパティパスが変わっている場合は内容が異なる
                    if (propA.propertyPath != propB.propertyPath)
                        return false;

                    // プレハブ関連やオブジェクト固有のパラメータは比較対象から外す
                    if (propA.propertyPath.StartsWith("m_CorrespondingSourceObject") ||
                        propA.propertyPath.StartsWith("m_PrefabInstance") ||
                        propA.propertyPath.StartsWith("m_PrefabAsset") ||
                        propA.propertyPath.StartsWith("m_GameObject") || 
                        propA.propertyPath.Contains("m_FileID") ||
                        propA.propertyPath.Contains("m_PathID") ||
                        propA.propertyPath == "m_LocalIdentfierInFile" ||
                        propA.propertyPath == "m_LocalIdentifierInFile"){
                            hasA = propA.Next(true);
                            hasB = propB.Next(true);
                            continue;
                    }

                    // プロパティのデータ値が異なる場合
                    if (!SerializedProperty.DataEquals(propA, propB)){
                        return false;
                    }

                    hasA = propA.Next(true);
                    hasB = propB.Next(true);
                }

                // 両方が最後のプロパティまで到達していれば完全一致
                return hasA == hasB;
            }
        }
    }
}


#endif