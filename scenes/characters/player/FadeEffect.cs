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

            // Skip redundant updates when value hasn't changed
            if (Mathf.IsEqualApprox(_fade, value))
            {
                return;
            }
            _fade = value;
            UpdateFade();
        }
    }

    [Export]
    private MeshInstance3D _meshInstance3D;
    private ShaderMaterial _shaderMaterial;

    public override void _Ready()
    {
        if (_meshInstance3D == null)
        {
            _meshInstance3D = GetNodeOrNull<MeshInstance3D>("MeshInstance3D");
        }

        if (_meshInstance3D != null)
        {
            _shaderMaterial = _meshInstance3D.MaterialOverride as ShaderMaterial;
            if (_shaderMaterial == null)
            {
                _shaderMaterial = _meshInstance3D.GetActiveMaterial(0) as ShaderMaterial;
            }
        }

        UpdateFade();
    }

    public void UpdateFade()
    {
        if (_meshInstance3D == null)
        {
            return;
        }

        if (_fade <= 0.0f)
        {
            _meshInstance3D.Visible = false;
        }
        else
        {
            _meshInstance3D.Visible = true;

            // Lazy lookup in case _Ready hasn't cached it yet (e.g., in [Tool] mode)
            if (_shaderMaterial == null)
            {
                _shaderMaterial = (_meshInstance3D.MaterialOverride ?? _meshInstance3D.GetActiveMaterial(0)) as ShaderMaterial;
            }

            _shaderMaterial?.SetShaderParameter("alpha", _fade);
        }
    }
}