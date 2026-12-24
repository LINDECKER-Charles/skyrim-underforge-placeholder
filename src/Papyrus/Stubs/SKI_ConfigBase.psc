ScriptName SKI_ConfigBase Extends Quest Hidden
{Members of SkyUI that UFTP_Menu uses, declared for the compiler only. Never compiled nor shipped: the real script comes from SkyUI, and a copy of ours would break every menu.}

String Property ModName Auto
Int Property TOP_TO_BOTTOM = 2 AutoReadOnly

Event OnConfigInit()
EndEvent

Event OnPageReset(String a_page)
EndEvent

Event OnSelectST()
EndEvent

Event OnDefaultST()
EndEvent

Event OnHighlightST()
EndEvent

Function SetCursorFillMode(Int a_fillMode)
EndFunction

Function AddToggleOptionST(String a_stateName, String a_text, Bool a_checked, Int a_flags = 0)
EndFunction

Function SetToggleOptionValueST(Bool a_checked, Bool a_noUpdate = False, String a_stateName = "")
EndFunction

Function SetInfoText(String a_text)
EndFunction
