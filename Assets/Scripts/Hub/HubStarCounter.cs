using TMPro;
using UnityEngine;

// Shows all the saved Chips (code name: stars) of the levels in the scene list.
[RequireComponent(typeof(TMP_Text))]
public class HubStarCounter : MonoBehaviour
{
    public string Label = "CHIPS: ";

    private void Start()
    {
        GetComponent<TMP_Text>().text = Label + LevelManager.GetTotalSavedStars();
    }
}
