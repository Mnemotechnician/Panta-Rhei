programmable-computer-verb-open = Open UI

programmable-computer-trademark = Nebula Computing™
programmable-computer-button-reset = Reset
programmable-computer-button-run = Run
programmable-computer-button-restart = Restart
programmable-computer-button-clear-console = Clear console
programmable-computer-button-guidebook = Open guidebook
programmable-computer-label-output = Output:
programmable-computer-label-intercept-input = Intercept input (hover for info)
programmable-computer-label-intercept-input-details =
    If checked, almost all keypresses from your client will be relayed to the window instead, allowing you to interact with the running program (if it accepts input).
    You will not be able to use any keybinds or move while this is active and the window is focused.
    You can press Ctrl+ESC to forcibly exit this mode.
programmable-computer-label-intercept-input-warning = Active. Press ctrl+esc to cancel.

# Info tab
programmable-computer-info-header-hardware = Hardware
programmable-computer-info-header-program = Installed program
programmable-computer-info-header-explanation = Explanation
programmable-computer-info-cpu = CPU: {$rate} instructions/sec, stack size {$stack} cells
programmable-computer-info-memory = RAM: {$capacity} cells
programmable-computer-info-storage = Storage: {$capacity} cells
programmable-computer-info-program-none = No program is loaded.
programmable-computer-info-program-loaded = Entry point {$entry}, {$size} cells

# Debugger tab
programmable-computer-debugger-label-address = Address and size:
programmable-computer-debugger-address-placeholder = 0x00000000
programmable-computer-debugger-size-placeholder = 8 to 256
programmable-computer-debugger-button-dump = Dump memory
programmable-computer-debugger-invalid-address = Invalid address or size.
programmable-computer-debugger-no-dump = No data yet. Enter an address and press "Dump memory".
programmable-computer-debugger-out-of-range = Address is outside of RAM (total {$total} cells).

programmable-computer-error-no-power = {THE($uid)} has no power.
programmable-computer-error-no-cpu = {THE($uid)} has no CPU to run on.
programmable-computer-error-bad-cpu = {THE($uid)} has an incompatible CPU.
programmable-computer-error-no-memory = {THE($uid)} has no memory to store data in.
programmable-computer-error-no-storage = {THE($uid)} has no storage to store data on.

# Construction
construction-graph-tag-computer-cpu = central processing unit
construction-graph-tag-computer-ram = a random access memory
construction-graph-tag-computer-storage = a storage drive

# Programmer
hardware-programmer-window-title = Hardware Programmer
hardware-programmer-dropdown-language-title = Choose a language
hardware-programmer-button-save = Save
hardware-programmer-button-load = Load
hardware-programmer-label-language = Language
hardware-programmer-label-settings = Settings
hardware-programmer-button-guidebook = Open guidebook
hardware-programmer-button-compile = Compile & Upload
hardware-programmer-button-clear-log = Clear Log
hardware-programmer-checkbox-run = Run after upload

hardware-programmer-error-no-target = No computer is connected. Use the programmer on a computer first.
hardware-programmer-error-cant-open = Failed to open the programmer interface.

# Prototypes
programming-language-ncasm-name = Nebula Computing Assembly
programming-language-ncasm-description = A low-level assembly language for NC virtual CPUs. Compiles directly to CPU instructions and gives full control over the CPU, memory and I/O ports.

