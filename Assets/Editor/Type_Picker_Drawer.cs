using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Vẽ field [SerializeReference, Type_Picker]: nút bên phải để chọn class con (Influ_Action_..., Influ_Condition_...),
/// rồi hiện các field của class đã chọn ngay bên dưới.
/// Lưu ý: bấm "+" trên List sẽ sao chép phần tử trước; hãy chọn lại loại ở nút để tạo bản mới độc lập.
/// </summary>
[CustomPropertyDrawer(typeof(Type_Picker_Attribute))]
public sealed class Type_Picker_Drawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.propertyType != SerializedPropertyType.ManagedReference)
        {
            EditorGUI.LabelField(position, label.text, "Type_Picker chỉ dùng với [SerializeReference].");
            return;
        }

        // Khối có field "label" (ví dụ Add Stats) thì dùng nó làm tên hiển thị.
        SerializedProperty labelField = property.FindPropertyRelative("label");
        if (labelField != null && labelField.propertyType == SerializedPropertyType.String &&
            !string.IsNullOrWhiteSpace(labelField.stringValue))
        {
            label = new GUIContent(labelField.stringValue);
        }

        EditorGUI.BeginProperty(position, label, property);

        float labelWidth = EditorGUIUtility.labelWidth;
        Rect buttonRect = new Rect(
            position.x + labelWidth,
            position.y,
            Mathf.Max(60f, position.width - labelWidth),
            EditorGUIUtility.singleLineHeight);

        object value = property.managedReferenceValue;
        string current = value == null ? "(None)" : Nice_Name(value.GetType());

        // Vẽ nút TRƯỚC để nút nhận click trước foldout của PropertyField.
        if (EditorGUI.DropdownButton(buttonRect, new GUIContent(current), FocusType.Keyboard))
        {
            Show_Menu(property);
        }

        EditorGUI.PropertyField(position, property, label, true);
        EditorGUI.EndProperty();
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUI.GetPropertyHeight(property, label, true);
    }

    private static void Show_Menu(SerializedProperty property)
    {
        Type baseType = Get_Field_Type(property);
        if (baseType == null) return;

        SerializedObject serializedObject = property.serializedObject;
        string path = property.propertyPath;
        Type currentType = property.managedReferenceValue?.GetType();

        var menu = new GenericMenu();
        menu.AddItem(new GUIContent("(None)"), currentType == null, () => Set_Value(serializedObject, path, null));

        var types = TypeCache.GetTypesDerivedFrom(baseType)
            .Where(t => !t.IsAbstract && !t.IsGenericType &&
                        !typeof(UnityEngine.Object).IsAssignableFrom(t) &&
                        t.IsDefined(typeof(SerializableAttribute), false) &&
                        t.GetConstructor(Type.EmptyTypes) != null)
            .OrderBy(t => t.Name);

        foreach (Type type in types)
        {
            Type captured = type;
            menu.AddItem(new GUIContent(Nice_Name(type)), type == currentType,
                () => Set_Value(serializedObject, path, Activator.CreateInstance(captured)));
        }

        menu.ShowAsContext();
    }

    private static void Set_Value(SerializedObject serializedObject, string path, object value)
    {
        serializedObject.Update();
        SerializedProperty property = serializedObject.FindProperty(path);
        if (property == null) return;

        property.managedReferenceValue = value;
        property.isExpanded = value != null;
        serializedObject.ApplyModifiedProperties();
    }

    // managedReferenceFieldTypename có dạng "TênAssembly TênKiểuĐầyĐủ".
    private static Type Get_Field_Type(SerializedProperty property)
    {
        string typeName = property.managedReferenceFieldTypename;
        if (string.IsNullOrEmpty(typeName)) return null;

        int space = typeName.IndexOf(' ');
        if (space < 0) return null;

        string assembly = typeName.Substring(0, space);
        string fullName = typeName.Substring(space + 1);
        return Type.GetType(fullName + ", " + assembly);
    }

    // "Influ_Action_Cast_Skill" -> "Cast Skill"
    private static string Nice_Name(Type type)
    {
        string name = type.Name;
        if (name.StartsWith("Influ_Action_")) name = name.Substring("Influ_Action_".Length);
        else if (name.StartsWith("Influ_Condition_")) name = name.Substring("Influ_Condition_".Length);

        return name.Replace('_', ' ');
    }
}
