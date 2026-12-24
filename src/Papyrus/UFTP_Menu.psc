ScriptName UFTP_Menu Extends SKI_ConfigBase
{Page of the mod in the menu of SkyUI. Without SkyUI this script does not load, and the rest of the mod never calls it: the global can be set from the console.}

GlobalVariable Property ShowHints Auto

Event OnConfigInit()
	ModName = "Underforge Totems"
EndEvent

Event OnPageReset(String asPage)
	SetCursorFillMode(TOP_TO_BOTTOM)
	AddToggleOptionST("Hints", "Show the hints", AreHintsShown())
EndEvent

Bool Function AreHintsShown()
	Return ShowHints.GetValue() != 0.0
EndFunction

Function SetHints(Bool abShown)
	ShowHints.SetValue(abShown as Float)
	SetToggleOptionValueST(abShown)
EndFunction

State Hints
	Event OnSelectST()
		SetHints(!AreHintsShown())
	EndEvent

	Event OnDefaultST()
		SetHints(True)
	EndEvent

	Event OnHighlightST()
		SetInfoText("On: examining an empty stand tells how to bring its totem back.\nOff: it only tells that the stand is empty.")
	EndEvent
EndState
