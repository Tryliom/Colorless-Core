using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ButtonController : MonoBehaviour
{
	[SerializeField] private bool _doNotScaleText;
	
    private Button _button;
    private TextMeshProUGUI _text;
    
    private void Awake()
    {
        _button = GetComponentInChildren<Button>();
        _text = GetComponentInChildren<TextMeshProUGUI>();
        
        if (_doNotScaleText) return;
        
        _text.fontSizeMin /= _button.transform.localScale.x;
        _text.fontSizeMax /= _button.transform.localScale.x;
    }
    
    private void Update()
    {
        _text.color = _button.interactable ? Color.white : new Color(1, 1, 1, 0.7f);
    }
    
    public Button GetButton()
    {
        if (!_button)
        {
            _button = GetComponentInChildren<Button>();
        }
        
        return _button;
    }
    
}