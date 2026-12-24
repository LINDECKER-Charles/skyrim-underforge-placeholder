ScriptName UFTP_Stand Extends ObjectReference
{What the crosshair meets on an empty stand of the Underforge: tells which totem is missing. The base game has a receptacle of its own at the same place, enabled once the totem can be put down. That one always comes first.}

UFTP_Keeper Property Keeper Auto
ObjectReference Property Receptacle Auto
{"Totem Receptacle" of the base game: enabled as long as the player can put the totem down.}
ObjectReference Property Totem Auto
{Totem of the base game: enabled by the receptacle, for good.}
ObjectReference Property Glass Auto
{Glass cast of the totem. It has no collision: the crosshair goes through it.}
Message Property Hint Auto
Message Property HuntHint Auto
{The player is after this very totem.}
Message Property EarlyHint Auto
{The Companions still have other matters to settle.}
Message Property CuredHint Auto
{The player does not carry the beast blood.}

Function Settle(ObjectReference akAnchor)
	UFTP_Room.Bring(Self, Receptacle, akAnchor)
	UFTP_Room.Bring(Glass, Totem, akAnchor)
EndFunction

Bool Function IsFilled()
	Return Totem.IsEnabled()
EndFunction

; The glass stays while the receptacle waits for its totem: it shows where to put it. Tells whether the stand was empty: what was done rests on it.
Bool Function Refresh()
	Bool Empty = !IsFilled()
	Show(Glass, Empty)
	Show(Self, Empty && !Receptacle.IsEnabled())
	Return Empty
EndFunction

Function Show(ObjectReference akWhat, Bool abShown)
	If abShown && akWhat.IsDisabled()
		akWhat.Enable()
	ElseIf !abShown && akWhat.IsEnabled()
		akWhat.Disable()
	EndIf
EndFunction

; Whatever the last refresh saw, a click meant for the base game is handed over to it.
Event OnActivate(ObjectReference akActionRef)
	If Receptacle.IsEnabled()
		Receptacle.Activate(akActionRef)
		Keeper.Watch()
	ElseIf IsFilled()
		Totem.Activate(akActionRef)
		Keeper.Watch()
	ElseIf akActionRef == Game.GetPlayer()
		Keeper.Tell(Self)
	EndIf
EndEvent
