#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// DEBUG: bắn thử phản hồi trúng đòn (VFX, âm thanh, rung, nháy, hit-stop, vignette) để cảm nhận / chỉnh Combat_Feedback_Config.
/// Tự có mặt trong Editor và Development Build (không cần thêm vào Scene). F9 bật/tắt bảng.
/// Khi bảng mở: F5 Hit, F6 Crit, F7 Kill, F8 Player bị trúng.
/// Bắn qua Combat_Events.Report như đòn thật nhưng KHÔNG trừ máu, nên bấm bao nhiêu cũng được.
/// Mục tiêu = quái gần Player nhất (không có thì dùng chính Player).
/// </summary>
public class Combat_Feedback_Debug : MonoBehaviour
{
    private enum Kind { Hit, Crit, Kill, Block, PlayerHurt }

    private static readonly string[] KindNames = { "Hit", "Crit", "Kill", "Block", "Player hurt" };

    private bool visible;
    private bool autoRepeat;
    private int autoKind = 1;
    private float autoInterval = 0.8f;
    private float nextAuto;
    private bool fxSlowMo;
    private bool pauseOnHit;
    private float pauseDelay = 0.06f;
    private string lastInfo = "";
    private Rect window = new Rect(Screen.width - 290, 20, 270, 330);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<Combat_Feedback_Debug>() != null) return;
        var go = new GameObject("[Combat_Feedback_Debug]");
        DontDestroyOnLoad(go);
        go.AddComponent<Combat_Feedback_Debug>();
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f9Key.wasPressedThisFrame) visible = !visible;
        if (!visible) return;

        if (kb.f5Key.wasPressedThisFrame) Fire(Kind.Hit);
        if (kb.f6Key.wasPressedThisFrame) Fire(Kind.Crit);
        if (kb.f7Key.wasPressedThisFrame) Fire(Kind.Kill);
        if (kb.f8Key.wasPressedThisFrame) Fire(Kind.PlayerHurt);

        if (autoRepeat && Time.unscaledTime >= nextAuto)
        {
            nextAuto = Time.unscaledTime + autoInterval;
            Fire((Kind)autoKind);
        }
    }

    private void OnGUI()
    {
        if (!visible) return;
        window = GUILayout.Window(GetInstanceID(), window, DrawWindow, "Combat FX Debug (F9)");
    }

    private void DrawWindow(int id)
    {
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Hit\nF5", GUILayout.Height(40))) Fire(Kind.Hit);
        if (GUILayout.Button("Crit\nF6", GUILayout.Height(40))) Fire(Kind.Crit);
        if (GUILayout.Button("Kill\nF7", GUILayout.Height(40))) Fire(Kind.Kill);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Block")) Fire(Kind.Block);
        if (GUILayout.Button("Player hurt (F8)")) Fire(Kind.PlayerHurt);
        GUILayout.EndHorizontal();

        GUILayout.Space(6);
        autoRepeat = GUILayout.Toggle(autoRepeat, " Tự lặp");
        if (autoRepeat)
        {
            autoKind = GUILayout.SelectionGrid(autoKind, KindNames, 3);
            GUILayout.Label($"Mỗi {autoInterval:0.00}s");
            autoInterval = GUILayout.HorizontalSlider(autoInterval, 0.15f, 2f);
        }

        GUILayout.Space(6);
        fxSlowMo = GUILayout.Toggle(fxSlowMo, " VFX chậm x0.25 (chỉ particle)");
        pauseOnHit = GUILayout.Toggle(pauseOnHit, " Dừng hình sau khi trúng (Editor)");
        if (pauseOnHit)
        {
            GUILayout.Label($"Dừng sau {pauseDelay:0.00}s");
            pauseDelay = GUILayout.HorizontalSlider(pauseDelay, 0f, 0.5f);
        }

        GUILayout.Space(6);
        GUILayout.Label(lastInfo);
        GUI.DragWindow();
    }

    // ------------------------------------------------------------------

    private void Fire(Kind kind)
    {
        Character_Stats player = FindPlayer();
        Character_Stats enemy = FindNearestEnemy(player);

        Character_Stats attacker, target;
        if (kind == Kind.PlayerHurt)
        {
            attacker = enemy;
            target = player;
        }
        else
        {
            attacker = player;
            target = enemy != null ? enemy : player;
        }

        if (target == null) { lastInfo = "Không có mục tiêu (cần Player hoặc quái)."; return; }

        float max = Mathf.Max(1f, target.MaxHealth);
        Damage_Result result = kind switch
        {
            Kind.Crit => new Damage_Result(Damage_Outcome.Hit, true, max * 0.3f, false),
            Kind.Kill => new Damage_Result(Damage_Outcome.Hit, false, max, true),
            Kind.Block => new Damage_Result(Damage_Outcome.Blocked, false, max * 0.05f, false),
            Kind.PlayerHurt => new Damage_Result(Damage_Outcome.Hit, false, max * 0.15f, false),
            _ => new Damage_Result(Damage_Outcome.Hit, false, max * 0.1f, false),
        };

        var before = new HashSet<ParticleSystem>(FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None));
        Combat_Events.Report(attacker, target, result);
        lastInfo = $"{KindNames[(int)kind]} → {target.name}" + (attacker != null ? $" (từ {attacker.name})" : "");

        if (fxSlowMo)
        {
            foreach (ParticleSystem ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (before.Contains(ps)) continue;
                var main = ps.main;
                main.simulationSpeed = 0.25f;
            }
        }

        if (pauseOnHit) StartCoroutine(PauseAfter(pauseDelay));
    }

    private static IEnumerator PauseAfter(float delay)
    {
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        Debug.Break(); // Editor: dừng hình, bấm Pause/Step để xem tiếp
    }

    private static Character_Stats FindPlayer()
    {
        GameObject go = GameObject.FindGameObjectWithTag("Player");
        return go != null ? go.GetComponent<Character_Stats>() : null;
    }

    private static Character_Stats FindNearestEnemy(Character_Stats player)
    {
        Vector3 from = player != null ? player.transform.position : Vector3.zero;
        Character_Stats best = null;
        float bestDist = float.MaxValue;
        foreach (Character_Stats s in FindObjectsByType<Character_Stats>(FindObjectsSortMode.None))
        {
            if (s == player || s.IsDead || !s.gameObject.activeInHierarchy) continue;
            float d = (s.transform.position - from).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = s; }
        }
        return best;
    }
}
#endif
