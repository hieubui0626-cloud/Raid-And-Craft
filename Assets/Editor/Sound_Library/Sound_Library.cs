using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Thư viện âm để chọn cho Combat_Feedback_Config (chỉ dùng trong Editor).
/// Dựng bằng menu RAC/Audio/Build Sound Library; xem / nghe / gán bằng RAC/Audio/Sound Library.
/// </summary>
public class Sound_Library : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public AudioClip clip;
        [Tooltip("Nhóm theo tên Kenney, ví dụ 'Punch heavy'.")]
        public string group;
        [Tooltip("Lệch cao độ so với bản gốc (bán cung). Âm = trầm hơn, dài hơn.")]
        public int semitones;
        public float length;
        [Tooltip("Số lần qua 0 mỗi giây: càng thấp càng trầm / tối.")]
        public float zeroCrossRate;
        [Tooltip("Tỉ lệ năng lượng dưới 250 Hz (0..1): càng cao càng nặng.")]
        public float lowShare;
        public float rms;

        /// <summary>Điểm "tối" 0..1 để sắp xếp: nhiều âm trầm, ít tần số cao.</summary>
        public float Darkness => Mathf.Clamp01(lowShare * 0.7f + (1f - Mathf.Clamp01(zeroCrossRate / 2000f)) * 0.3f);
    }

    public List<Entry> entries = new List<Entry>();
}
