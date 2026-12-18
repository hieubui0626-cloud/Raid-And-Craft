using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Một lớp rải: lấy asset theo category + tag, đặt trong dải khoảng cách tới lối đi.</summary>
[Serializable]
public class Env_Layer
{
    public string name = "Layer";
    public bool enabled = true;
    public Env_Category category = Env_Category.Plant;
    [Tooltip("Lọc theo tag (phân tách bằng dấu phẩy, khớp 1 tag là được). Rỗng = mọi asset của category.")]
    public string tags = "";
    public int count = 100;
    [Tooltip("Scale ngẫu nhiên của instance (nhân thêm scaleRange của asset).")]
    public Vector2 scale = new Vector2(1f, 1.5f);
    [Tooltip("Khoảng cách tới biên lối đi (m): âm = bên trong lối đi, dương = bên ngoài. x = tối thiểu, y = tối đa.")]
    public Vector2 distanceFromPath = new Vector2(0.6f, 20f);
    [Range(0f, 1f), Tooltip("Mật độ ở rìa xa so với sát lối đi (1 = đều, 0 = thưa dần hết).")]
    public float farDensity = 0.3f;
    [Tooltip("Khoảng cách tối thiểu giữa 2 instance cùng layer (m). Với layer khác: dùng số nhỏ hơn trong spacing của hai layer (để layer thưa như đuốc không bị cây dày chặn hết).")]
    public float spacing = 1.5f;
    [Tooltip("Bật để layer dùng vùng riêng (thay vì Area của profile). Dùng cho vòng đá viền: Area Override = cả sàn, Hole = phần bên trong.")]
    public bool customArea = false;
    public Rect areaOverride = new Rect(-40f, -40f, 80f, 80f);
    [Tooltip("Khoét lỗ ở giữa vùng (width/height = 0 là không khoét). Chỉ dùng khi Custom Area bật.")]
    public Rect hole = new Rect(0f, 0f, 0f, 0f);
    public float yOffset = 0f;
    public bool snapToGround = false;
    public bool randomYaw = true;
    public int seed = 1;
}

/// <summary>Công thức dựng môi trường cho 1 scene: vùng, lối đi, vùng cấm, các layer rải.</summary>
[CreateAssetMenu(menuName = "RAC/Environment/Build Profile", fileName = "Env_Profile")]
public class Env_Build_Profile : ScriptableObject
{
    [Tooltip("Tên GameObject gốc chứa mọi thứ tool sinh ra (tạo ở root scene). Object tay đặt nên nằm ngoài.")]
    public string rootName = "Env_Generated";
    [Tooltip("Đường dẫn hierarchy tới object chứa mesh lối đi (vd: Layout/Walkable). Dùng để đo khoảng cách tới lối đi.")]
    public string pathObject = "Layout/Walkable";
    [Tooltip("Vùng rải theo mặt phẳng XZ (x,y = góc dưới-trái; width,height = kích thước).")]
    public Rect area = new Rect(-33f, -20f, 66f, 128f);
    public float groundY = 0f;
    [Tooltip("Vùng cấm rải (XZ): suối, cầu, cổng, điểm spawn...")]
    public List<Rect> exclusions = new List<Rect>();
    [Tooltip("Các object đặt tay cần tránh (đường dẫn hierarchy); lấy vị trí các con trực tiếp.")]
    public List<string> avoidPaths = new List<string>();
    public float avoidRadius = 2f;
    public List<Env_Layer> layers = new List<Env_Layer>();

    public void AddSampleLayers()
    {
        layers.Add(new Env_Layer { name = "Cây thấp - sát lối đi", category = Env_Category.Plant, count = 250, scale = new Vector2(1.2f, 2f), distanceFromPath = new Vector2(0.6f, 6f), farDensity = 0.8f, spacing = 1.2f, seed = 11 });
        layers.Add(new Env_Layer { name = "Cây thấp - xa", category = Env_Category.Plant, count = 200, scale = new Vector2(1.2f, 2f), distanceFromPath = new Vector2(6f, 40f), farDensity = 0.3f, spacing = 1.5f, seed = 12 });
        layers.Add(new Env_Layer { name = "Đá viền", category = Env_Category.Rock, count = 40, scale = new Vector2(1f, 1.8f), distanceFromPath = new Vector2(1f, 9f), farDensity = 1f, spacing = 2.5f, seed = 13 });
    }
}
