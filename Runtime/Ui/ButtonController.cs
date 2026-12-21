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
        // Inactive children included: the text is disabled on a button showing only an icon
        _button = GetComponentInChildren<Button>(true);
        _text = GetComponentInChildren<TextMeshProUGUI>(true);
        
        if (_doNotScaleText || !_text)
        {
            return;
        }
        
        _text.fontSizeMin /= _button.transform.localScale.x;
        _text.fontSizeMax /= _button.transform.localScale.x;
    }
    
    private void Update()
    {
        if (!_text)
        {
            return;
        }
        
        _text.color = _button.interactable ? Color.white : new Color(1, 1, 1, 0.7f);
    }
    
    public Button GetButton()
    {
        if (!_button)
        {
            _button = GetComponentInChildren<Button>(true);
        }
        
        return _button;
    }
    
}