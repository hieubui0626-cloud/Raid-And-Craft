using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>TEST: spawn quái quanh object này và log máu, để kiểm tra modifier áp lên quái mới.</summary>
public class Enemy_Debug_Spawner : MonoBehaviour
{
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField, Min(1)] private int count = 1;
    [SerializeField, Min(0f)] private float radius = 3f;

    [ContextMenu("Spawn quái")]
    private void Spawn()
    {
        if (!Application.isPlaying || enemyPrefab == null) { Debug.LogWarning("Cần Play và gán Enemy Prefab."); return; }

        for (int i = 0; i < count; i++)
        {
            Vector2 o = Random.insideUnitCircle * radius;
            Vector3 p = transform.position + new Vector3(o.x, 0f, o.y);
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) p = hit.position;

            GameObject enemy = Instantiate(enemyPrefab, p, Quaternion.identity);
            StartCoroutine(LogNextFrame(enemy.GetComponent<Character_Stats>()));
        }
    }

    // Enemy_Scene_Level áp modifier ở Start, nên đợi 1 frame rồi mới đọc máu.
    private IEnumerator LogNextFrame(Character_Stats stats)
    {
        yield return null;
        if (stats != null) Debug.Log($"[MỚI] {stats.name}: {stats.CurrentHealth:0}/{stats.MaxHealth:0} HP", stats);
    }

    [ContextMenu("Liệt kê máu mọi quái")]
    private void LogAll()
    {
        foreach (Enemy_Scene_Level e in FindObjectsByType<Enemy_Scene_Level>(FindObjectsSortMode.None))
        {
            var s = e.GetComponent<Character_Stats>();
            if (s != null) Debug.Log($"{s.name}: {s.CurrentHealth:0}/{s.MaxHealth:0} HP", s);
        }
    }
}