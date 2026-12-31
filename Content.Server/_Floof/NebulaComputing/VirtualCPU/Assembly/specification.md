# Introduction
This is a specification for the NebulaASM assembly language.

NebulaASM is a primitive assembly language. It does not feature advanced capabilities like multi-file processing,
structures, and other features modern assembly languages have.

# Syntax
A NebulaASM program is a sequence of statements.

Statements are separated by semicolons.

Each statement can either instruct the compiler to do something (e.g. create a new label or section)
or specify an instruction to output to the binary file.

# File format
Each file must begin with some compiler instructions.

Until a section is made, no assembly instructions can be specified.

# Sections
A section is created using the following syntax:
```asm
.section name {
    // statements
}
```
Everything inside the curly brackets belongs to that section.

The section execution starts in can be specified using `.start <name>`. Sections are separated by section boundary
instructions, so execution will never fall through into the next section unless a jump is used.

# Labels
A label is created using the following syntax:
```asm
label:
    // statements
```

# Operands
Instructions take operands separated by commas. An operand can be one of the following:

- Immediate: an integer literal (e.g. `5`, `-1`, `0x20`) or the name of a label/section, which is replaced by its address.
- Register: the name of a CPU register, e.g. `rax`, `rsp`, `rbp`, `rip`. All register names start with an "R".
- Static memory: `[label]` or `[123]` - the value is read from (or written to) the memory at the specified address.
- Dynamic memory: `[reg]`, `[reg + offset]`, `[reg - offset]`, `[reg << shift]`, `[reg << shift + offset]` -
  the address is calculated as `(registerValue << shift) + offset`, where offset is a signed 16-bit integer and
  shift is an unsigned 8-bit integer. Only these 5 dynamic address resolution schemas are supported.

Examples:
```asm
mov rax, 5             // rax = 5
mov rax, someLabel     // rax = address of someLabel
mov rax, [someLabel]   // rax = value stored at someLabel
mov rax, [rdx]         // rax = value stored at an address, the address is taken from rdx
mov [rdx + 4], rax     // store the value of rax at the address (rdx + 4)
mov rax, [rbp - 2]     // load rax from the address rbp - 2
```

Register names are reserved and cannot be used as labels.

# Instructions
An instruction is created using the following syntax:
```asm
instruction operand1, operand2, ...
```

Unlike the previous version of the CPU, instructions no longer implicitly pop values from the stack.
Values are passed around using registers, and the stack is only used by `push`, `pop`, `call`, `ret`, `enter` and `leave`.

Some instructions take two operands: the destination and a source. If both are the same register,
both operands still have to be written out explicitly.
```asm
mov rax, 1
add rax, rax, 2
inc rax, rax
```

## Simple instructions
These instructions take no operands:
- `nop` - do nothing.
- `halt` - stop execution completely.
- `yield` - skips the remainder of the CPU's current computational turn and resumes from the next instruction on the next turn.
  Useful to call while spin-waiting on the clock, so the CPU does not burn its whole instruction budget polling.
- `leave` - exit from a function. This resets the stack pointer to the beginning of the current stack frame, then pops a function return address and jumps to that address.
  Use it like "return" in higher-level languages.
- `invalid`

## Data movement
- `mov dst, src` - copy the value of src to dst.
- `push src` - push src onto the stack.
- `pop dst` - pop a value from the stack and write it to dst. If dst is an immediate value, the popped value is dropped.

## Binary operations
Binary operations take three operands: the destination where the result will be written, and the two inputs used in the operation.
Operation names are self-explanatory.
```asm
operation dst, a, b
```

Integer operations:
- Numeric: `add`, `sub`, `mul`, `div`, `mod`
- Logical: `and`, `or`, `xor`. These are integer-only.

Floating-point operations:
- `fadd`, `fsub`, `fmul`, `fdiv`, `fmod`, `fpow`

## Unary operations
Unary operations take two operands: the destination and the input.
```asm
operation dst, a
```

Integer operations:
- `neg`, `abs`, `not`, `inc`, `dec`

Floating-point operations:
- `fneg`, `fabs`, `fsqrt`, `fsin`, `fcos`, `ftan`, `fasin`, `facos`, `fatan`, `finc`, `fdec`, `ffloor`, `fceil`, `fround`, `ftrunc`, `flog`

## Jumps
- `jmp addr` - unconditionally jump to the specified address.
- Conditional jumps take a single address and jump to it if the condition matches the result of the last `cmp`:
  - `jmpeq addr` - values are equal.
  - `jmpneq addr` - values are not equal.
  - `jmpg addr` - the first value is greater than the second.
  - `jmpl addr` - the first value is lower than the second.
  - `jmpge addr`, `jmpgeq addr` - the first value is greater than or equal to the second.
  - `jmple addr`, `jmpleq addr` - the first value is lower than or equal to the second.

The legacy form `jmpc addr <type>` is still accepted, where `<type>` is one of `equal`, `notEqual`, `greater`, `lower`, `greaterEq`, `lowerEq`.

## Comparisons
- `cmp a, b` - compare two signed integer values and set RFLAGS.
- `fcmp a, b` - compare two floating point values and set RFLAGS.
- `ucmp a, b` - compare two unsigned integer values and set RFLAGS.

## Input and output
- `out port, value` - output value to the specified port. Port 0 is the console. This MAY block if the output queue is full.
- `in port, dst` - read a value from the specified port into dst. Port 0 is the console. This MAY block until input is available.

## Calls and stack frames
- `call addr` - push the instruction pointer onto the stack and jump to the specified address.
- `ret [num]` - pop the return address from the stack and jump to it, then clear `num` arguments from the stack.
  If `num` is omitted, it defaults to 0.
- `enter num` - push RBP onto the stack, copy RSP to RBP and allocate `num` variables on the stack.
- `leave` - set RSP to RBP and pop the old RBP from the stack.

# Numbers
Numbers in NebulaASM can be written in any of the following syntaxes:

## Integer
- 123
- -123
- 0x16DEC13A1
- -0xff

## Float
- 1.0
- -1.0
- 345

Float literals can only be used in data definitions.

## Character arrays
- "Hello, world!"
- 'Hello, world!'
- "Hello world!", 0x0A, "Newline", 0x00
- 123

# Data
Data embeddings are created using the following syntax:
```asm
.section data {
    int a 123
    int b 456
    char c "Hello, world!"
    float pi 3.14
}
```

You can also declare variables, arrays, and unnamed data inside other sections, but that is not recommended.
Each `int` and `float` value occupies one memory cell. Each character of a `char` array occupies one memory cell.

# Arrays
Arrays are created using the following syntax:
- int array_name 1, 2, 3, 4, 5, 6
- char array_name "Hello, world!", 0x0A, "Newline", 0x00

The label of an array points to its first element.

A numeric initializer may be followed by `[N]` to repeat it `N` times in total:
- `int zeros 0[1000]` - 1000 cells, all zero
- `float ones 1.0[64]` - 64 cells of 1.0
- `int mixed 0[16], 1, 2` - 16 zeroes, then a 1, then a 2

`N` must be a positive integer. Repeat syntax is not supported on string initializers.

# Program example
```asm
// Start at the "code" section, skipping "data"
// without this, the CPU would try to execute the data section as code and run into invalid instructions or go haywire
.start code;

// This is where we store global variables
// You can declare more than one data section (under different names) if you feel like it.
.section data {
    int counter 0
    int a 6
    int b 2
}

// This contains the code.
// You can declare multiple code sections and call them like functions.
// Keep in mind that between sections, a special boundary instruction is inserted which will cause the CPU to halt execution to avoid accidental spill-overs.
.section code {
    // Loop on counter until 10. Each time, multiply a by b and add a to b, and output a.
    loop:
        // Multiply a by b, then add a to b.  Then write a into the console.
        mov rax, [a]       // rax = read from variable a
        mov rbx, [b]       // rbx = read from varaible b
        mul rax, rax, rbx  // rax = rax * rbx
        add rbx, rbx, rax  // rbx += rax
        mov [a], rax       // a = rax
        mov [b], rbx       // b = rbx

        out 0, rax         // print the character stored in RAX into the console (port 0). The register stores a character CODE.

        // Increment counter by one. Keep in mind that we cannot do this in-place because operation commands only work with data in registers.
        // This isn't really necessary as nothing above mutates the RCX register - we could just store the counter variable in RCX and it wouldnt change anything.
        mov rcx, [counter] // rcx = counter
        inc rcx, rcx       // rcx = rcx + 1
        mov [counter], rcx // counter = rcx

        // Jump to the start of the loop if the value in rcx (equal to counter) is less than 10
        cmp rcx, 10
        jmpl loop
    halt
}
```

# Functions
You can implement functions by wrapping the function code in a section and using a `ret` instruction at its end.
You can then call the function by using the `call` command with the section name as the argument.

Arguments can be passed through registers or by `push`ing them on the stack before `call`ing the function.
Note that when you use the `call` instruction, the CPU puts the return address on the stack.

To access stack arguments, set up a stack frame using `enter` and `leave`:
```asm
.section printStackFree {
    enter 0
    mov rax, [rbp - 2] // The argument is located below the return address and the old RBP
    out 0, rax
    leave
    ret 1 // Pop the return address and clear 1 argument from the stack
}
```

The `ret <num>` instruction pops the return address and then clears `num` values from the stack.
This is effectively the number of arguments the function accepts, allowing the callee to do post-call cleanup.
