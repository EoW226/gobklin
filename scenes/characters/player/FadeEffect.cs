using Godot;

[Tool]
[GlobalClass]
public partial class FadeEffect : Node3D
{
    private float _fade = 0.0f;

    [Export(PropertyHint.Range, "0.0,1.0,0.01")]
    public float Fade
    {
        get => _fade;
        set
        {
            _fade = value;
            if (IsInsideTree())
            {
                UpdateFade();
            }
        }
    }

    private MeshInstance3D _meshInstance3D;

    public override void _Ready()
    {
        _meshInstance3D = GetNodeOrNull<MeshInstance3D>("MeshInstance3D");
        UpdateFade();
    }

    public void UpdateFade()
    {
        if (_meshInstance3D == null)
        {
            _meshInstance3D = GetNodeOrNull<MeshInstance3D>("MeshInstance3D");
            if (_meshInstance3D == null)
            {
                return;
            }
        }

        if (_fade <= 0.0f)
        {
            _meshInstance3D.Visible = false;
        }
        else
        {
            _meshInstance3D.Visible = true;

            var mat = _meshInstance3D.MaterialOverride as ShaderMaterial;
            if (mat == null)
            {
                mat = _meshInstance3D.GetActiveMaterial(0) as ShaderMaterial;
            }

            mat?.SetShaderParameter("alpha", _fade);
        }
    }
}