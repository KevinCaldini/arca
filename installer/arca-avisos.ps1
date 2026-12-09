# Cria a tarefa que confere os vencimentos e mostra a notificação do Windows
# (roda como o usuário que estiver conectado: ao entrar no Windows e todo dia às 9h).
param([string]$Exe)
$ErrorActionPreference = 'Stop'
try {
    $a  = New-ScheduledTaskAction -Execute $Exe -Argument '--avisos'
    $t1 = New-ScheduledTaskTrigger -AtLogOn
    $t1.Delay = 'PT2M'
    $t2 = New-ScheduledTaskTrigger -Daily -At '09:00'
    $p  = New-ScheduledTaskPrincipal -GroupId 'S-1-5-32-545' -RunLevel Limited
    $s  = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 5)
    Register-ScheduledTask -TaskName 'Arca Avisos' -Action $a -Trigger $t1,$t2 -Principal $p -Settings $s -Force | Out-Null
} catch {
    Write-Output $_.Exception.Message
    exit 1
}
