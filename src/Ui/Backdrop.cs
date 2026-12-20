using Godot;

namespace SpireSelect;

internal static class Backdrop
{
    public static ShaderMaterial? Frost(Control node, float light, Restore undo)
    {
        if (node.Material != null) return null;
        // A detail can open above another screen-texture shader. Capture this layer's own backdrop.
        var parent = node.GetParent();
        var copy = new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport };
        parent.AddChild(copy);
        undo.Remember(copy, () => { copy.Hide(); copy.QueueFree(); });
        parent.MoveChild(copy, node.GetIndex());
        var shader = new Shader { Code = """
            shader_type canvas_item;
            uniform sampler2D behind : hint_screen_texture, repeat_disable, filter_linear_mipmap;
            uniform float light;
            void fragment() {
                COLOR = vec4(textureLod(behind, SCREEN_UV, 3.3).rgb * light, min(COLOR.a * 1.18, 1.0));
            }
            """ };
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("light", light);
        undo.Remember(node, () => { if (node.Material == material) node.Material = null; });
        node.Material = material;
        return material;
    }
}
