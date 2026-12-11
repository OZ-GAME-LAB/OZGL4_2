using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

internal sealed class ItemShapeEditor : VisualElement
{
    private readonly ItemData item;
    private readonly SerializedObject asset;
    private readonly IntegerField columns = new IntegerField("가로") { isDelayed = true };
    private readonly IntegerField rows = new IntegerField("세로") { isDelayed = true };
    private readonly ScrollView grid = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
    private readonly Label status = new Label();

    public ItemShapeEditor(ItemData item, SerializedObject asset)
    {
        this.item = item;
        this.asset = asset;
        Add(new Label("가방 점유 모양") { style = { unityFontStyleAndWeight = FontStyle.Bold } });
        Add(columns);
        Add(rows);
        grid.style.maxHeight = 300;
        Add(grid);
        Add(status);
        columns.RegisterValueChangedCallback(e => Resize(e.newValue, item.Data.height));
        rows.RegisterValueChangedCallback(e => Resize(item.Data.width, e.newValue));
        this.TrackSerializedObjectValue(asset, _ => Draw());
        Draw();
    }

    private void Resize(int width, int height)
    {
        var old = item.Data;
        if (width < 1 || height < 1 || (long)width * height > 1024)
        {
            Draw();
            status.text = "가로와 세로는 1 이상, 클릭 편집 영역은 최대 1024칸입니다.";
            return;
        }
        string shape = "";
        if (!string.IsNullOrEmpty(old.shape))
        {
            var lines = Enumerable.Range(0, height).Select(y => new string(Enumerable.Range(0, width)
                .Select(x => old.IsOccupied(x, y) ? '1' : '0').ToArray())).ToArray();
            if (!lines.Any(line => line.Contains("1"))) lines[0] = "1" + lines[0].Substring(1);
            shape = string.Join("/", lines);
        }
        Save(width, height, shape);
    }

    private void Toggle(int x, int y)
    {
        var current = item.Data;
        var cells = string.IsNullOrEmpty(current.shape)
            ? string.Join("/", Enumerable.Repeat(new string('1', current.width), current.height)).ToCharArray()
            : current.shape.ToCharArray();
        int index = y * (current.width + 1) + x;
        cells[index] = cells[index] == '1' ? '0' : '1';
        if (!cells.Contains('1')) { status.text = "점유 칸을 하나 이상 남겨 주세요."; return; }
        Save(current.width, current.height, new string(cells));
    }

    private void Save(int width, int height, string shape)
    {
        asset.Update();
        var data = asset.FindProperty("data");
        data.FindPropertyRelative("width").intValue = width;
        data.FindPropertyRelative("height").intValue = height;
        data.FindPropertyRelative("shape").stringValue = shape.Contains("0") ? shape : "";
        asset.ApplyModifiedProperties();
        Draw();
    }

    private void Draw()
    {
        if (!item) return;
        var data = item.Data;
        columns.SetValueWithoutNotify(data.width);
        rows.SetValueWithoutNotify(data.height);
        bool fixedSize = data.category == ItemCategory.Gem || data.category == ItemCategory.Consumable;
        columns.SetEnabled(!fixedSize || data.width != 1);
        rows.SetEnabled(!fixedSize || data.height != 1);
        grid.Clear();
        if (data.width < 1 || data.height < 1 || (long)data.width * data.height > 1024)
        {
            status.text = "클릭 편집을 사용하려면 크기를 1~1024칸으로 조정하세요.";
            return;
        }
        int occupied = 0;
        for (int y = 0; y < data.height; y++)
        {
            var line = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            grid.Add(line);
            for (int x = 0; x < data.width; x++)
            {
                int col = x, row = y;
                bool on = data.IsOccupied(x, y);
                if (on) occupied++;
                line.Add(new Button(() => Toggle(col, row)) {
                    name = $"cell-{x}-{y}", text = on ? "■" : "□",
                    tooltip = $"{x + 1}열 {y + 1}행",
                    style = { width = 30, height = 28, flexShrink = 0,
                        backgroundColor = on ? new Color(.12f, .46f, .45f) : new Color(.25f, .25f, .25f),
                        color = Color.white }
                });
            }
        }
        status.text = $"점유 {occupied}칸";
    }
}
