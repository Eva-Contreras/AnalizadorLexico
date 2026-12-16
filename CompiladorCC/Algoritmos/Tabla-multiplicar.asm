.MODEL SMALL
.STACK 100H

.DATA
    N DW ?
    C DW ?
    R DW ?
    t1 DW ?
    t2 DW ?
    t3 DW ?
    MSG1 DB "Ingresa un numero:", '$'

.CODE
MAIN PROC
    MOV AX, @DATA
    MOV DS, AX

    ; 1: (=, 0, , N)
    MOV AX, 0
    MOV N, AX
    ; 2: (=, 1, , C)
    MOV AX, 1
    MOV C, AX
    ; 3: (=, 0, , R)
    MOV AX, 0
    MOV R, AX
    ; 4: (PRINT, "Ingresa un numero:", , )
    MOV DX, OFFSET MSG1
    MOV AH, 9
    INT 21H
    MOV AH, 2
    MOV DL, 13
    INT 21H
    MOV DL, 10
    INT 21H
    ; 5: (READ, N, , )
    CALL LEER_NUM
    MOV N, AX
    ; 6: (=, 1, , C)
    MOV AX, 1
    MOV C, AX
L1:
    ; 8: (<=, C, 10, t1)
    MOV AX, C
    CMP AX, 10
    MOV t1, 1
    JLE CMP_FIN1
    MOV t1, 0
CMP_FIN1:
    ; 9: (IF_TRUE, t1, , L2)
    MOV AX, t1
    CMP AX, 0
    JE CMP_FIN2
    JMP L2
CMP_FIN2:
    ; 10: (GOTO, , , L3)
    JMP L3
L2:
    ; 12: (*, N, C, t2)
    MOV AX, N
    MOV BX, C
    IMUL BX
    MOV t2, AX
    ; 13: (=, t2, , R)
    MOV AX, t2
    MOV R, AX
    ; 14: (PRINT, t2, , )
    MOV AX, t2
    CALL IMPRIMIR_NUM
    MOV AH, 2
    MOV DL, 13
    INT 21H
    MOV DL, 10
    INT 21H
    ; 15: (+, C, 1, t3)
    MOV AX, C
    ADD AX, 1
    MOV t3, AX
    ; 16: (=, t3, , C)
    MOV AX, t3
    MOV C, AX
    ; 17: (GOTO, , , L1)
    JMP L1
L3:

    MOV AH, 4CH
    INT 21H
MAIN ENDP

IMPRIMIR_NUM PROC
    PUSH AX
    PUSH BX
    PUSH CX
    PUSH DX
    CMP AX, 0
    JGE POSITIVO
    PUSH AX
    MOV DL, '-'
    MOV AH, 2
    INT 21H
    POP AX
    NEG AX
POSITIVO:
    MOV BX, 10
    XOR CX, CX
DIVIDIR:
    XOR DX, DX
    DIV BX
    PUSH DX
    INC CX
    CMP AX, 0
    JNE DIVIDIR
MOSTRAR:
    POP DX
    ADD DL, '0'
    MOV AH, 2
    INT 21H
    LOOP MOSTRAR
    POP DX
    POP CX
    POP BX
    POP AX
    RET
IMPRIMIR_NUM ENDP

LEER_NUM PROC
    PUSH BX
    PUSH CX
    PUSH DX
    XOR BX, BX
    XOR CX, CX
LEER_CAR:
    MOV AH, 1
    INT 21H
    CMP AL, '-'
    JNE NO_NEGATIVO
    MOV CX, 1
    JMP LEER_CAR
NO_NEGATIVO:
    CMP AL, 13
    JE FIN_LEER
    CMP AL, '0'
    JB LEER_CAR
    CMP AL, '9'
    JA LEER_CAR
    SUB AL, '0'
    XOR AH, AH
    PUSH AX
    MOV AX, 10
    MUL BX
    MOV BX, AX
    POP AX
    ADD BX, AX
    JMP LEER_CAR
FIN_LEER:
    CMP CX, 0
    JE FIN_SIGNO
    NEG BX
FIN_SIGNO:
    MOV DL, 10
    MOV AH, 2
    INT 21H
    POP DX
    POP CX
    MOV AX, BX
    POP BX
    RET
LEER_NUM ENDP

END MAIN
