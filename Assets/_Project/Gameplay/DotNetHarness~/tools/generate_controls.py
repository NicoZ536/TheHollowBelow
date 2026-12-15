#!/usr/bin/env python3
"""Generates Gameplay/Input/HollowBelowControls.inputactions (single source for the default bindings).

Deterministic action/binding GUIDs (uuid5) keep the asset diff-stable. Run after changing bindings:
    python3 "Assets/_Project/Gameplay/DotNetHarness~/tools/generate_controls.py"
"""
import json
import os
import uuid

NS = uuid.UUID('6c1d7a7e-3f5a-4d39-9a52-1f0d0d8e4b11')
KM = "KeyboardMouse"
GP = "Gamepad"
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Input", "HollowBelowControls.inputactions")


def gid(s):
    return str(uuid.uuid5(NS, s))


def action(m, name, typ, ctrl=""):
    return {"name": name, "type": typ, "id": gid(m + "/" + name), "expectedControlType": ctrl, "processors": "",
            "interactions": "", "initialStateCheck": typ == "Value"}


def bind(m, act, path, groups, name="", composite=False, part=False, processors=""):
    return {"name": name, "id": gid(m + "/" + act + "/" + path + "/" + name + groups), "path": path, "interactions": "",
            "processors": processors, "groups": groups, "action": act, "isComposite": composite, "isPartOfComposite": part}


def wasd(m, act, keys, groups, name):
    out = [bind(m, act, "2DVector", groups, name, composite=True)]
    for part, key in zip(("up", "down", "left", "right"), keys):
        out.append(bind(m, act, "<Keyboard>/" + key, groups, part, part=True))
    return out


def player_map():
    m = "Player"
    buttons = ["Sprint", "Crouch", "Sneak", "Jump", "Interact", "Flashlight", "Inventory", "QuickHeal", "HoldBreath", "Journal",
               "EquipPrimary", "EquipSecondary", "EquipToggle", "CycleDevice", "Watch"]
    acts = [action(m, "Move", "Value", "Vector2"), action(m, "LookMouse", "Value", "Vector2"), action(m, "LookStick", "Value", "Vector2")]
    acts += [action(m, b, "Button", "Button") for b in buttons]
    b = wasd(m, "Move", ("w", "s", "a", "d"), KM, "WASD")
    b.append(bind(m, "Move", "<Gamepad>/leftStick", GP, processors="StickDeadzone(min=0.15,max=0.95)"))
    b.append(bind(m, "LookMouse", "<Mouse>/delta", KM))
    b.append(bind(m, "LookStick", "<Gamepad>/rightStick", GP, processors="StickDeadzone(min=0.12,max=0.95)"))
    for a, k, g in [("Sprint", "<Keyboard>/leftShift", KM), ("Sprint", "<Gamepad>/leftStickPress", GP),
                    ("Crouch", "<Keyboard>/c", KM), ("Crouch", "<Keyboard>/leftCtrl", KM), ("Crouch", "<Gamepad>/buttonEast", GP),
                    ("Sneak", "<Keyboard>/leftAlt", KM), ("Sneak", "<Gamepad>/leftTrigger", GP),
                    ("Jump", "<Keyboard>/space", KM), ("Jump", "<Gamepad>/buttonSouth", GP),
                    ("Interact", "<Keyboard>/e", KM), ("Interact", "<Mouse>/leftButton", KM), ("Interact", "<Gamepad>/buttonWest", GP),
                    ("Flashlight", "<Keyboard>/f", KM), ("Flashlight", "<Gamepad>/rightShoulder", GP),
                    ("Inventory", "<Keyboard>/tab", KM), ("Inventory", "<Keyboard>/i", KM), ("Inventory", "<Gamepad>/buttonNorth", GP),
                    ("QuickHeal", "<Keyboard>/h", KM), ("QuickHeal", "<Gamepad>/dpad/up", GP),
                    ("HoldBreath", "<Mouse>/rightButton", KM), ("HoldBreath", "<Gamepad>/rightTrigger", GP),
                    ("Journal", "<Keyboard>/j", KM), ("Journal", "<Gamepad>/select", GP),
                    ("EquipPrimary", "<Keyboard>/r", KM), ("EquipPrimary", "<Gamepad>/dpad/right", GP),
                    ("EquipSecondary", "<Keyboard>/t", KM), ("EquipSecondary", "<Gamepad>/dpad/left", GP),
                    ("EquipToggle", "<Keyboard>/q", KM), ("EquipToggle", "<Gamepad>/dpad/down", GP),
                    ("CycleDevice", "<Keyboard>/g", KM), ("CycleDevice", "<Gamepad>/leftShoulder", GP),
                    ("Watch", "<Keyboard>/v", KM), ("Watch", "<Gamepad>/rightStickPress", GP)]:
        b.append(bind(m, a, k, g))
    return {"name": m, "id": gid(m), "actions": acts, "bindings": b}


def ui_map():
    m = "UI"
    acts = [action(m, "Navigate", "PassThrough", "Vector2"), action(m, "Submit", "Button", "Button"), action(m, "Cancel", "Button", "Button"),
            action(m, "Point", "PassThrough", "Vector2"), action(m, "Click", "PassThrough", "Button"),
            action(m, "ScrollWheel", "PassThrough", "Vector2"), action(m, "Pause", "Button", "Button")]
    b = [bind(m, "Navigate", "<Gamepad>/leftStick", GP), bind(m, "Navigate", "<Gamepad>/dpad", GP)]
    b += wasd(m, "Navigate", ("upArrow", "downArrow", "leftArrow", "rightArrow"), KM, "Arrows")
    for a, k, g in [("Submit", "<Keyboard>/enter", KM), ("Submit", "<Gamepad>/buttonSouth", GP), ("Cancel", "<Keyboard>/escape", KM),
                    ("Cancel", "<Gamepad>/buttonEast", GP), ("Point", "<Mouse>/position", KM), ("Click", "<Mouse>/leftButton", KM),
                    ("ScrollWheel", "<Mouse>/scroll", KM), ("Pause", "<Keyboard>/escape", KM), ("Pause", "<Gamepad>/start", GP)]:
        b.append(bind(m, a, k, g))
    return {"name": m, "id": gid(m), "actions": acts, "bindings": b}


def debug_map():
    m = "Debug"
    return {"name": m, "id": gid(m), "actions": [action(m, "ToggleOverlay", "Button", "Button")],
            "bindings": [bind(m, "ToggleOverlay", "<Keyboard>/f3", KM)]}


asset = {"name": "HollowBelowControls", "maps": [player_map(), ui_map(), debug_map()], "controlSchemes": [
    {"name": KM, "bindingGroup": KM, "devices": [{"devicePath": "<Keyboard>", "isOptional": False, "isOR": False},
                                                 {"devicePath": "<Mouse>", "isOptional": False, "isOR": False}]},
    {"name": GP, "bindingGroup": GP, "devices": [{"devicePath": "<Gamepad>", "isOptional": False, "isOR": False}]}]}

with open(OUT, "w", encoding="utf-8") as f:
    f.write(json.dumps(asset, indent=4) + "\n")
print("written", os.path.normpath(OUT))
