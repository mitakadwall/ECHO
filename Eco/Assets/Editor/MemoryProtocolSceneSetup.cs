#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Eco.Combat;
using Eco.MemoryFragments;
using Eco.Puzzle;

namespace Eco.Editor
{
    public static class MemoryProtocolSceneSetup
    {
        private const string GameplayPath = "Assets/Scenes/Gameplay.unity";

        [MenuItem("Tools/Eco/Configurar Protocolo de Memória (NEXUS)")]
        public static void SetupMemoryProtocol()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Gameplay")
            {
                scene = EditorSceneManager.OpenScene(GameplayPath, OpenSceneMode.Single);
            }

            // 1. Ensure MemoryProtocolManager and MemoryFragmentOverlayUI exist
            MemoryProtocolManager manager = Object.FindAnyObjectByType<MemoryProtocolManager>();
            if (manager == null)
            {
                GameObject mgrGo = new GameObject("MemoryProtocolManager");
                Undo.RegisterCreatedObjectUndo(mgrGo, "Create MemoryProtocolManager");
                manager = mgrGo.AddComponent<MemoryProtocolManager>();
            }
            EditorUtility.SetDirty(manager.gameObject);

            MemoryFragmentOverlayUI overlay = Object.FindAnyObjectByType<MemoryFragmentOverlayUI>();
            if (overlay == null)
            {
                GameObject ovGo = new GameObject("MemoryFragmentOverlayUI");
                Undo.RegisterCreatedObjectUndo(ovGo, "Create MemoryFragmentOverlayUI");
                overlay = ovGo.AddComponent<MemoryFragmentOverlayUI>();
            }
            EditorUtility.SetDirty(overlay.gameObject);

            Transform p5 = FindTransformByName("PAVIMENTO_5");
            Transform p4 = FindTransformByName("PAVIMENTO_4");
            Transform p3 = FindTransformByName("PAVIMENTO_3");
            Transform p2 = FindTransformByName("PAVIMENTO_2");

            // 2. Pavimento 05 — Protocol Introduction Trigger (just outside Sala 5A exit)
            GameObject introTriggerGo = FindOrCreateObject("ProtocolIntroTrigger_P5", p5);
            introTriggerGo.transform.position = new Vector3(9.20f, 43.80f, -0.35f);
            introTriggerGo.transform.rotation = Quaternion.identity;
            introTriggerGo.transform.localScale = Vector3.one;
            BoxCollider introCol = EnsureTriggerBox(introTriggerGo, new Vector3(4.8f, 3.2f, 2.6f));
            if (introTriggerGo.GetComponent<ProtocolIntroTrigger>() == null)
            {
                Undo.AddComponent<ProtocolIntroTrigger>(introTriggerGo);
            }
            EditorUtility.SetDirty(introTriggerGo);
            EditorUtility.SetDirty(introCol);

            // 3. Configure FragileGrate startsUnlocked states
            FragileGrate grateP5 = FindGrateByName("impacto");
            if (grateP5 != null)
            {
                Undo.RecordObject(grateP5, "Unlock Pavimento 05 Grate");
                grateP5.ConfigureStartsUnlocked(true);
                EditorUtility.SetDirty(grateP5);
            }

            FragileGrate grateP4 = FindGrateByName("impacto.001");
            if (grateP4 != null)
            {
                Undo.RecordObject(grateP4, "Gate Pavimento 04 Grate");
                grateP4.ConfigureStartsUnlocked(false);
                EditorUtility.SetDirty(grateP4);
            }

            FragileGrate grateP3 = FindGrateByName("impacto.002");
            if (grateP3 != null)
            {
                Undo.RecordObject(grateP3, "Gate Pavimento 03 Grate");
                grateP3.ConfigureStartsUnlocked(false);
                EditorUtility.SetDirty(grateP3);
            }

            // 4. Pavimento 04 — MemoryCheckTrigger (1 fragment: frag P4 / frag_01_p4)
            Vector3 p4Pos = GetAnchorPosition(grateP4 != null ? grateP4.gameObject : null, new Vector3(14.61f, 31.74f, 6.75f)) + Vector3.up * 1.5f;
            ConfigureCheckTrigger(
                "MemoryCheckTrigger_P4",
                p4,
                p4Pos,
                new Vector3(11.0f, 3.2f, 8.8f),
                4,
                MemoryProtocolDialogues.Pavimento4Fragments,
                grateP4,
                null);

            // 5. Pavimento 03 — MemoryCheckTrigger (2 fragments: frag P3 / frag_02_p3, frag 2 P3 / frag_03_p3)
            Vector3 p3Pos = GetAnchorPosition(grateP3 != null ? grateP3.gameObject : null, new Vector3(-14.70f, 21.26f, 6.75f)) + Vector3.up * 1.5f;
            ConfigureCheckTrigger(
                "MemoryCheckTrigger_P3",
                p3,
                p3Pos,
                new Vector3(11.0f, 3.2f, 8.8f),
                3,
                MemoryProtocolDialogues.Pavimento3Fragments,
                grateP3,
                null);

            // 6. Pavimento 02 — MemoryCheckTrigger (2 fragments: frag P2 / frag_04_p2, frag 2 P2 / frag_05_p2)
            // Linked to Pavimento2ColorPuzzleController so 'bloqueado' opens automatically ONLY when
            // both the color puzzle AND the P2 fragments verification are complete.
            Transform bloqueadoTr = FindTransformByName("bloqueado");
            Vector3 p2Pos = GetAnchorPosition(bloqueadoTr != null ? bloqueadoTr.gameObject : null, new Vector3(14.85f, 10.95f, 6.75f)) + Vector3.up * 1.5f;
            Pavimento2ColorPuzzleController p2Puzzle = Object.FindAnyObjectByType<Pavimento2ColorPuzzleController>();
            ConfigureCheckTrigger(
                "MemoryCheckTrigger_P2",
                p2,
                p2Pos,
                new Vector3(11.0f, 3.2f, 8.8f),
                2,
                MemoryProtocolDialogues.Pavimento2Fragments,
                null,
                p2Puzzle);

            // 7. Pavimento 02 — Color Puzzle Approach Trigger (in front of 'puzzle cores')
            Transform puzzleCoresTr = FindTransformByName("puzzle cores");
            Vector3 puzzleTriggerPos = GetAnchorPosition(
                puzzleCoresTr != null ? puzzleCoresTr.gameObject : null,
                new Vector3(0.00f, 16.85f, -3.44f)) + new Vector3(0f, 0.65f, 1.94f);
            GameObject p2PuzzleIntroGo = FindOrCreateObject("Pavimento2PuzzleIntroTrigger_P2", p2);
            p2PuzzleIntroGo.transform.position = puzzleTriggerPos;
            p2PuzzleIntroGo.transform.rotation = Quaternion.identity;
            p2PuzzleIntroGo.transform.localScale = Vector3.one;
            BoxCollider p2PuzzleCol = EnsureTriggerBox(p2PuzzleIntroGo, new Vector3(7.0f, 3.6f, 6.5f));
            Pavimento2PuzzleIntroTrigger p2PuzzleIntro = p2PuzzleIntroGo.GetComponent<Pavimento2PuzzleIntroTrigger>();
            if (p2PuzzleIntro == null) p2PuzzleIntro = Undo.AddComponent<Pavimento2PuzzleIntroTrigger>(p2PuzzleIntroGo);
            Undo.RecordObject(p2PuzzleIntro, "Configure Pavimento2PuzzleIntroTrigger_P2");
            p2PuzzleIntro.Configure(p2Puzzle);
            EditorUtility.SetDirty(p2PuzzleIntroGo);
            EditorUtility.SetDirty(p2PuzzleCol);
            EditorUtility.SetDirty(p2PuzzleIntro);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[MemoryProtocolSceneSetup] Protocolo de Memória da NEXUS configurado e salvo em Gameplay.unity (P5 Intro + P4/P3/P2 MemoryCheckTriggers + P2 Puzzle Cores Intro).");
        }

        private static void ConfigureCheckTrigger(
            string objectName,
            Transform parent,
            Vector3 worldPos,
            Vector3 boxSize,
            int floorNumber,
            string[] fragmentIds,
            FragileGrate grate,
            Pavimento2ColorPuzzleController p2Puzzle)
        {
            GameObject go = FindOrCreateObject(objectName, parent);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            BoxCollider col = EnsureTriggerBox(go, boxSize);
            MemoryCheckTrigger trigger = go.GetComponent<MemoryCheckTrigger>();
            if (trigger == null) trigger = Undo.AddComponent<MemoryCheckTrigger>(go);

            Undo.RecordObject(trigger, $"Configure {objectName}");
            trigger.Configure(floorNumber, fragmentIds, grate, p2Puzzle);

            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(col);
            EditorUtility.SetDirty(trigger);
        }

        private static GameObject FindOrCreateObject(string name, Transform parent)
        {
            Transform existing = FindTransformByName(name);
            if (existing != null)
            {
                if (parent != null && existing.parent != parent)
                {
                    existing.SetParent(parent, true);
                }
                return existing.gameObject;
            }

            GameObject go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            if (parent != null) go.transform.SetParent(parent, true);
            return go;
        }

        private static BoxCollider EnsureTriggerBox(GameObject go, Vector3 size)
        {
            BoxCollider col = go.GetComponent<BoxCollider>();
            if (col == null) col = Undo.AddComponent<BoxCollider>(go);
            col.isTrigger = true;
            col.center = Vector3.zero;
            col.size = size;
            return col;
        }

        private static Vector3 GetAnchorPosition(GameObject go, Vector3 fallback)
        {
            if (go == null) return fallback;
            Collider col = go.GetComponent<Collider>();
            return col != null ? col.bounds.center : go.transform.position;
        }

        private static Transform FindTransformByName(string exactName)
        {
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (t != null && t.name == exactName) return t;
            }
            return null;
        }

        private static FragileGrate FindGrateByName(string exactName)
        {
            foreach (FragileGrate g in Object.FindObjectsByType<FragileGrate>(FindObjectsInactive.Include))
            {
                if (g != null && g.name == exactName) return g;
            }
            return null;
        }
    }
}
#endif
