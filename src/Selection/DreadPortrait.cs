using Godot;

namespace SpireSelect.Selection;

// The original full-screen grayscale pass outputs an opaque rectangle. Keep the
// character-specific parameters, but leave empty pixels clear above the tower.
internal static class DreadPortrait
{
    private const string Grayscale = """
        shader_type canvas_item;
        render_mode unshaded, blend_disabled;
        uniform sampler2D art : hint_screen_texture, repeat_disable, filter_nearest;
        uniform float brightness = 1.0;
        uniform float contrast = 1.0;
        void fragment() {
            vec4 pixel = texture(art, SCREEN_UV);
            float luma = dot(pixel.rgb, vec3(0.2126, 0.7152, 0.0722));
            float mid = pixel.a * 0.5;
            float value = ((luma - mid) * contrast + mid) * brightness;
            COLOR = vec4(vec3(clamp(value, 0.0, pixel.a)), pixel.a);
        }
        """;

    public static void Mount(SubViewport viewport, Restore restore)
    {
        var gray = viewport.GetNode<ColorRect>("GrayScaler");
        if (gray.Material is not ShaderMaterial original || !gray.Visible)
            throw new InvalidOperationException("Missing Dread grayscale pass");
        var clear = viewport.TransparentBg;
        restore.Remember(viewport, () => viewport.TransparentBg = clear);
        viewport.TransparentBg = true;
        var pass = new ShaderMaterial { Shader = new Shader { Code = Grayscale } };
        void Sync()
        {
            pass.SetShaderParameter("brightness", original.GetShaderParameter("brightness"));
            pass.SetShaderParameter("contrast", original.GetShaderParameter("contrast"));
        }
        Sync();
        // NDreadScreen keeps the original material and updates it on character switches.
        var animation = viewport.GetNode<Control>("AnimatedBg");
        void Refresh(Node child) => Callable.From(Sync).CallDeferred();
        animation.ChildEnteredTree += Refresh;
        restore.Remember(animation, () => animation.ChildEnteredTree -= Refresh);
        restore.Remember(gray, () => gray.Material = original);
        gray.Material = pass;
    }
}
