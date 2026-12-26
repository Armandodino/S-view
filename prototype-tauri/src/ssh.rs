use serde::{Deserialize, Serialize};
use std::{io::Read, process::{Command, Stdio}, thread, time::{Duration, Instant}};

#[derive(Clone, Deserialize)]
pub struct Target {
    pub host: String,
    pub user: String,
    pub port: u16,
}
#[derive(Debug, Serialize)]
pub struct Metrics {
    pub uptime: u64,
    pub ram: u8,
    pub disk: u8,
    pub load: f64,
}

fn field(s: &str, max: usize) -> bool {
    !s.is_empty() && s.len() <= max && !s.starts_with('-')
        && s.bytes().all(|b| b.is_ascii_alphanumeric() || b"._-".contains(&b))
        && s.bytes().any(|b| b.is_ascii_alphanumeric())
}
fn validate(t: &Target) -> Result<(), String> {
    let host_ok = field(&t.host,253) || t.host.parse::<std::net::Ipv6Addr>().is_ok();
    if !host_ok || !field(&t.user,64) || t.port == 0 {
        return Err("Hôte, compte ou port SSH invalide.".into());
    }
    Ok(())
}

// Script constant. Les champs du formulaire ne font jamais partie du script.
const PROBE: &str = r#"export LC_ALL=C
up=$(awk '{print int($1)}' /proc/uptime) || exit 2
ram=$(awk '/^MemTotal:/{t=$2}/^MemAvailable:/{a=$2;found=1}END{if(t>0 && found)print int((t-a)*100/t);else exit 2}' /proc/meminfo) || exit 2
disk=$(df -Pk / | awk 'END{gsub(/%/,"",$5);print $5}') || exit 2
load=$(awk '{print $1}' /proc/loadavg) || exit 2
printf 'LWSMETRICS %s %s %s %s\n' "$up" "$ram" "$disk" "$load""#;

fn parse(data: &str) -> Result<Metrics, String> {
    let err = "Mesures Linux indisponibles ou incomplètes.";
    let line = data.lines().find_map(|line| line.strip_prefix("LWSMETRICS ")).ok_or(err)?;
    let p: Vec<&str> = line.split_whitespace().collect();
    if p.len() != 4 { return Err(err.into()); }
    let m = Metrics {
        uptime: p[0].parse().map_err(|_| err)?,
        ram: p[1].parse().map_err(|_| err)?,
        disk: p[2].parse().map_err(|_| err)?,
        load: p[3].parse().map_err(|_| err)?,
    };
    if m.ram > 100 || m.disk > 100 || !m.load.is_finite() || m.load < 0.0 {
        return Err(err.into());
    }
    Ok(m)
}
fn limited(r: impl Read) -> String {
    let mut data = Vec::new();
    let _ = r.take(16384).read_to_end(&mut data);
    String::from_utf8_lossy(&data).into_owned()
}
pub fn read(t: Target) -> Result<Metrics, String> {
    validate(&t)?;
    #[cfg(windows)]
    let mut cmd = {
        use std::os::windows::process::CommandExt;
        let root = std::env::var_os("SystemRoot").ok_or("Dossier Windows introuvable.")?;
        let mut command = Command::new(std::path::PathBuf::from(root).join("System32/OpenSSH/ssh.exe"));
        command.creation_flags(0x08000000);
        command
    };
    #[cfg(not(windows))]
    let mut cmd = Command::new("/usr/bin/ssh");
    let mut child = cmd.args(["-F", "none", "-T", "-n", "-a", "-x",
         "-o", "BatchMode=yes", "-o", "StrictHostKeyChecking=yes",
         "-o", "UpdateHostKeys=no", "-o", "ClearAllForwardings=yes",
         "-o", "PreferredAuthentications=publickey", "-o", "ConnectTimeout=8",
         "-o", "ConnectionAttempts=1", "-p", &t.port.to_string(),
         "-l", &t.user, "--", &t.host, PROBE])
        .stdin(Stdio::null()).stdout(Stdio::piped()).stderr(Stdio::piped())
        .spawn().map_err(|_| "Client OpenSSH Windows introuvable ou inaccessible.")?;
    let out = child.stdout.take().ok_or("Sortie OpenSSH indisponible.")?;
    let err = child.stderr.take().ok_or("Retour OpenSSH indisponible.")?;
    let stdout = thread::spawn(move || limited(out));
    let stderr = thread::spawn(move || limited(err));
    let start = Instant::now();
    let status = loop {
        match child.try_wait() {
            Ok(Some(s)) => break s,
            Ok(None) if start.elapsed() < Duration::from_secs(14) => thread::sleep(Duration::from_millis(80)),
            _ => {
                let _ = child.kill();
                let _ = child.wait();
                return Err("SSH sans réponse après 14 s. Vérifiez le réseau et le port.".into());
            }
        }
    };
    let s = stdout.join().unwrap_or_default();
    let e = stderr.join().unwrap_or_default().to_lowercase();
    if !status.success() {
        return Err(if e.contains("host key") || e.contains("identification has changed") {
            "Clé d’hôte inconnue ou modifiée. Vérifiez son empreinte auprès de LWS avant de l’enregistrer dans OpenSSH."
        } else if e.contains("permission denied") {
            "Accès refusé. Vérifiez le compte SSH et la clé de votre agent OpenSSH."
        } else if status.code() == Some(2) {
            "Les indicateurs nécessitent un serveur Linux avec /proc, awk et df."
        } else {
            "Connexion SSH impossible. Vérifiez l’adresse, le port et les autorisations."
        }.to_string());
    }
    parse(&s)
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn reject_options_and_fragments() {
        for host in ["-V", "a b", "a@b", "x;ls", "a\nb", "foo:xyz", "x%h"] {
            assert!(validate(&Target{host:host.into(), user:"suivi".into(), port:22}).is_err());
        }
        for host in ["vps.example.org", "192.0.2.1", "2001:db8::ff"] {
            assert!(validate(&Target{host:host.into(), user:"suivi".into(), port:22}).is_ok());
        }
    }
    #[test]
    fn bounded_metrics() {
        let m = parse("Bonjour\nLWSMETRICS 7200 16 57 0.11\n").unwrap();
        assert_eq!((m.ram, m.disk, m.uptime), (16,57,7200));
        assert!(parse("LWSMETRICS 120 101 34 0.23").is_err());
        assert!(parse("LWSMETRICS 120 11 34 NaN").is_err());
        assert!(parse("LWSMETRICS 120 11").is_err());
    }
}
