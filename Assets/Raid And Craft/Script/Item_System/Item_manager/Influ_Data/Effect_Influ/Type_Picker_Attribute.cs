using System;
using UnityEngine;

/// <summary>
/// Đặt cùng [SerializeReference] lên một field (hoặc List) kiểu class trừu tượng
/// để Inspector hiện nút chọn class con (ví dụ chọn Influ_Action_Cast_Skill, Influ_Action_Leech...).
/// Drawer nằm ở Assets/Editor/Type_Picker_Drawer.cs.
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class Type_Picker_Attribute : PropertyAttribute
{
}
