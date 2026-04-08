# Quadcopter Drone Physics and Control Model

## Overview

A quadcopter (quadrotor) is an unmanned aerial vehicle (UAV) lifted and propelled by four rotors. The rotors are arranged symmetrically at the ends of a rigid cross-frame (either `+` or `X` configuration). By varying the relative speed of each rotor, the quadcopter achieves controlled flight along all six degrees of freedom (DoF): surge (forward/back), sway (left/right), heave (up/down), roll, pitch, and yaw.

---

## Coordinate System

The simulator uses a **right-handed** coordinate system consistent with Unity's left-handed world space (axes are mapped accordingly in code):

| Axis | Description               |
|------|---------------------------|
| X    | Right (positive = right)  |
| Y    | Up (positive = up)        |
| Z    | Forward (positive = forward) |

All forces and torques are computed in the drone's **body frame** and then transformed into the world frame by Unity's `Rigidbody` component.

---

## Motor Layout — X Configuration

```
     Front
  [M1]   [M2]
    \     /
     \   /
      [+]          ← Center of Mass
     /   \
    /     \
  [M3]   [M4]
     Back
```

| Motor | Position    | Spin Direction |
|-------|-------------|----------------|
| M1    | Front-Left  | Clockwise (CW) |
| M2    | Front-Right | Counter-CW (CCW) |
| M3    | Back-Left   | Counter-CW (CCW) |
| M4    | Back-Right  | Clockwise (CW) |

Alternating spin directions cancel the net aerodynamic torque at hover and allow yaw control by unbalancing the two pairs.

---

## Physics Model

### 1. Motor Thrust

Each motor produces a thrust force proportional to the **square** of its angular velocity:

```
F_i = k_T · ω_i²
```

| Symbol | Meaning                                      |
|--------|----------------------------------------------|
| F_i    | Thrust force of motor i (N)                  |
| k_T    | Thrust coefficient (N·s²/rad²)               |
| ω_i    | Angular velocity of motor i (rad/s)          |

The total thrust acts along the drone's local **+Y** axis (upward through the frame):

```
F_total = F1 + F2 + F3 + F4
```

### 2. Aerodynamic Reaction Torque

Each spinning rotor generates a reaction torque around the drone's yaw axis, opposing the motor's own spin:

```
M_i = k_Q · ω_i²
```

| Symbol | Meaning                                       |
|--------|-----------------------------------------------|
| M_i    | Reaction torque of motor i (N·m)              |
| k_Q    | Torque coefficient (N·m·s²/rad²)              |

Net yaw torque:

```
M_yaw = (M2 + M3) − (M1 + M4)
```

(CCW motors are positive; CW motors are negative.)

### 3. Roll and Pitch Torques

Roll and pitch arise from thrust differences across the arm pairs. With arm length `L` (distance from center to motor):

```
M_roll  = L · [(F2 + F4) − (F1 + F3)]   ← positive = roll right
M_pitch = L · [(F3 + F4) − (F1 + F2)]   ← positive = pitch forward
```

### 4. Equations of Motion

**Translational** (Newton's second law in world frame):

```
m · a = R · [0, F_total, 0]ᵀ + [0, −m·g, 0]ᵀ
```

where `R` is the rotation matrix from body frame to world frame, `m` is mass, and `g` is gravitational acceleration.

**Rotational** (Euler's equations in body frame):

```
I · α = τ − ω_body × (I · ω_body)
```

where `I` is the inertia tensor, `α` is angular acceleration, `τ = [M_roll, M_yaw, M_pitch]ᵀ`, and `ω_body` is the current angular velocity in body frame.

In Unity, both equations are handled automatically by the `Rigidbody` component; the simulator only needs to compute and apply the correct forces and torques each `FixedUpdate` frame.

### 5. Drag

Two types of aerodynamic drag are applied:

* **Linear drag** — opposes translational velocity:  
  `F_drag = −k_drag_linear · v`

* **Angular drag** — opposes rotational velocity:  
  `M_drag = −k_drag_angular · ω`

Unity's `Rigidbody.drag` and `Rigidbody.angularDrag` properties implement these directly.

---

## Control Model

### Pilot Inputs

The pilot commands are normalised to the range **[−1, +1]** (or **[0, 1]** for throttle in acro mode):

| Channel  | Symbol | Meaning                                 |
|----------|--------|-----------------------------------------|
| Throttle | T      | Collective thrust (0 = no thrust, 1 = max) |
| Roll     | R      | Tilt left (−1) / right (+1)             |
| Pitch    | P      | Tilt backward (−1) / forward (+1)       |
| Yaw      | Y      | Rotate counter-CW (−1) / CW (+1)        |

### Motor Mixing

Normalized pilot inputs are mixed into per-motor throttle commands:

```
ω1 = base + T − R − P − Y    (Front-Left,  CW)
ω2 = base + T + R − P + Y    (Front-Right, CCW)
ω3 = base + T − R + P + Y    (Back-Left,   CCW)
ω4 = base + T + R + P − Y    (Back-Right,  CW)
```

`base` is an optional hover offset that can be tuned to achieve stable hover at mid-throttle. Each value is clamped to `[0, 1]` before being converted to actual motor RPM or directly used as a force multiplier.

### Flight Modes

| Mode           | Behaviour |
|----------------|-----------|
| **Stabilized** | Auto-levels roll and pitch when sticks are centered. A PID loop drives the angular error to zero. |
| **Acro**       | Rate mode — stick deflection commands a rotation *rate*. No auto-leveling. Preferred for freestyle FPV flying. |

---

## Input Devices and Mappings

### Keyboard

| Key              | Channel  | Value       |
|------------------|----------|-------------|
| `W`              | Throttle | +increment  |
| `S`              | Throttle | −increment  |
| `A`              | Yaw      | −1          |
| `D`              | Yaw      | +1          |
| `↑` / `↓`        | Pitch    | +1 / −1     |
| `←` / `→`        | Roll     | −1 / +1     |

### Mouse

| Input           | Channel | Notes                              |
|-----------------|---------|------------------------------------|
| Mouse X         | Roll    | Scaled by sensitivity factor       |
| Mouse Y         | Pitch   | Scaled by sensitivity factor       |
| Left button held| Throttle| Increments throttle while held     |
| Right button held| Yaw    | Uses mouse X for yaw when held     |

### Joystick / Gamepad (Mode 2 — most common RC layout)

| Stick / Axis          | Channel  |
|-----------------------|----------|
| Left Stick X          | Yaw      |
| Left Stick Y          | Throttle |
| Right Stick X         | Roll     |
| Right Stick Y         | Pitch    |

### Dedicated RC Controller (USB HID)

Dedicated FPV controllers (e.g. Taranis via USB, Betaflight Joystick) appear as standard HID joystick devices and are handled by Unity's `Input.GetAxis` with axis names configurable through the Input Manager or the new Input System.

---

## PID Stabilization (Stabilized Mode)

A separate PID controller runs for each of the three angular axes (roll, pitch, yaw rate):

```
error(t)    = setpoint(t) − measured(t)
integral(t) = integral(t−Δt) + error(t) · Δt
derivative  = (error(t) − error(t−Δt)) / Δt

output(t)   = Kp · error + Ki · integral + Kd · derivative
```

**Suggested starting gains** (tune per drone weight/frame):

| Axis  | Kp   | Ki   | Kd    |
|-------|------|------|-------|
| Roll  | 4.0  | 0.5  | 0.1   |
| Pitch | 4.0  | 0.5  | 0.1   |
| Yaw   | 2.0  | 0.2  | 0.05  |

---

## Key Physical Parameters

| Parameter             | Typical Value | Description                                  |
|-----------------------|---------------|----------------------------------------------|
| Mass                  | 0.5–2.0 kg    | Total drone mass                             |
| Arm length (L)        | 0.15–0.25 m   | Center to motor distance                     |
| Thrust coefficient k_T| 3×10⁻⁵        | Motor thrust per rad²/s²                     |
| Torque coefficient k_Q| 7.5×10⁻⁷      | Reaction torque per rad²/s²                  |
| Max motor RPM         | 8 000–12 000  | ~838–1 257 rad/s                             |
| Linear drag           | 0.1–0.5       | Unity Rigidbody drag                         |
| Angular drag          | 0.1–0.3       | Unity Rigidbody angularDrag                  |

---

## Block Diagram

```
Pilot Input ──► Input Handler ──► Channel Values (T, R, P, Y)
                                          │
                              (Stabilized Mode Only)
                                    PID Loop
                                (error → correction)
                                          │
                                  Motor Mixer
                             (T,R,P,Y → ω1,ω2,ω3,ω4)
                                          │
                              ┌───────────┴────────────┐
                          Motor Physics            Motor Physics
                          (F = k_T·ω²)             (M = k_Q·ω²)
                              └───────────┬────────────┘
                                    Rigidbody
                              (AddRelativeForce /
                               AddRelativeTorque)
                                          │
                                  Drone Transform
                                 (position, rotation)
```
