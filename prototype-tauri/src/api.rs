use std::{io::Read, time::Duration};
use reqwest::{blocking::{Client, Response}, redirect::Policy, Method, Url};
use serde::{Deserialize, Serialize};
use zeroize::Zeroizing;
use chrono::{NaiveDate, DateTime};
use roxmltree::Node;

#[derive(Deserialize)]
pub struct Login {
    user: String, key: String,
    #[serde(default)]
    url: String,
}
pub struct Account {
    user: String, key: Zeroizing<String>, url: String,
}
impl From<Login> for Account {
    fn from(v: Login) -> Self { Self { user: v.user.trim().to_owned(), key: Zeroizing::new(v.key), url: v.url.trim().to_owned() } }
}

fn client() -> Result<Client,String> {
    Client::builder().https_only(true).redirect(Policy::none())
        .timeout(Duration::from_secs(22)).connect_timeout(Duration::from_secs(9))
        .build().map_err(|_| "Impossible de créer le client HTTPS.".to_string())
}
fn body(r: Response, expected: u16) -> Result<String,String> {
    let code = r.status().as_u16();
    if code != expected {
        return Err(match code {
            401 | 403 => "Accès refusé. Vérifiez les identifiants et les éventuelles restrictions IP.".into(),
            301..=308 => "Redirection refusée. Utilisez l’adresse HTTPS finale.".into(),
            404 => "Adresse ou dossier introuvable.".into(),
            429 => "Trop de requêtes. Réessayez plus tard.".into(),
            _ => format!("Réponse inattendue du service (HTTP {code}).")
        });
    }
    const MAX: u64 = 8 * 1024 * 1024;
    let mut data = String::new();
    r.take(MAX+1).read_to_string(&mut data).map_err(|_| "Réponse illisible.")?;
    if data.len() as u64 > MAX {return Err("Inventaire trop grand (8 Mio). Ciblez un sous-dossier.".into());}
    Ok(data)
}
#[derive(Serialize,Deserialize, Debug)]
pub struct Hosting {
    pub domain: String,
    pub date_expiration: Option<String>,
    pub package: Option<String>,
    pub lws_domain: Option<bool>,
}
#[derive(Deserialize)]
struct List { code: u16, data: Vec<Hosting> }
fn parse_list(s:&str) -> Result<Vec<Hosting>,String> {
    let mut list:List = serde_json::from_str(s).map_err(|_| "Format de réponse LWS inattendu. Vérifiez les accès API.")?;
    if list.code != 200 {return Err("LWS n’a pas confirmé la lecture des hébergements.".into());}
    for item in &mut list.data {
        if item.domain.is_empty() || item.domain.len()>253 || item.domain.chars().any(|c| c.is_control()) {
            return Err("Domaine invalide dans la réponse LWS.".into());
        }
        item.date_expiration = item.date_expiration.as_deref()
            .and_then(|d| NaiveDate::parse_from_str(d,"%Y-%m-%d").ok())
            .map(|d| d.to_string());
    }
    Ok(list.data)
}
pub fn domains(a:&Account) -> Result<Vec<Hosting>,String> {
    if a.user.is_empty() || !a.user.bytes().all(|b|b.is_ascii_digit()) || a.key.is_empty() {
        return Err("Utilisez le numéro client LWS sans le préfixe LWS- et la clé API.".into());
    }
    let r = client()?.get("https://api.lws.net/v1/hosting/0/list")
        .header("X-Auth-Login",a.user.as_str()).header("X-Auth-Pass",a.key.as_str())
        .send().map_err(|_| "API LWS inaccessible. Vérifiez la connexion et les paramètres HTTPS.")?;
    parse_list(&body(r, 200)?)
}

#[derive(Debug,Serialize)]
pub struct Entry { name:String, folder:bool, size:Option<u64>, modified:Option<i64> }
#[derive(Debug,Serialize)]
pub struct Folder { used:Option<u64>, free:Option<u64>, entries:Vec<Entry> }

fn tag(n:Node<'_, '_>, name:&str) -> bool { n.has_tag_name(("DAV:",name)) }
fn prop<'a,'i>(r:Node<'a,'i>, name:&str) -> Option<Node<'a,'i>> {
    r.children().filter(|n|tag(*n,"propstat")).filter(|p| {
        p.children().find(|n|tag(*n,"status")).and_then(|s|s.text())
            .and_then(|s|s.split_whitespace().nth(1)) == Some("200")
    }).filter_map(|p|p.children().find(|n|tag(*n,"prop")))
      .find_map(|p|p.children().find(|n|tag(*n,name)))
}
fn number(r:Node<'_, '_>,name:&str) -> Option<u64> {
    prop(r,name).and_then(|v|v.text()).and_then(|v|v.trim().parse().ok())
}
fn path(s:&str) -> Result<String,String> {
    percent_encoding::percent_decode_str(s.trim_end_matches('/')).decode_utf8()
        .map(|v|v.into_owned()).map_err(|_|"Chemin WebDAV invalide.".into())
}
fn parse_dav(s:&str, url:&Url) -> Result<Folder,String> {
    let xml = roxmltree::Document::parse(s).map_err(|_|"Réponse WebDAV illisible.")?;
    let base = path(url.path())?;
    let mut result = Folder {used:None,free:None, entries:Vec::new()};
    let mut root = false;
    for r in xml.root_element().children().filter(|n| tag(*n,"response")) {
        let href = r.children().find(|n|tag(*n,"href")).and_then(|n|n.text()).ok_or("Chemin WebDAV absent.")?;
        let u = url.join(href).map_err(|_|"Chemin invalide.")?;
        let location = path(u.path())?;
        let res = prop(r,"resourcetype").ok_or("Propriétés WebDAV inaccessibles.")?;
        let folder = res.children().any(|n|tag(n,"collection"));
        if location == base {
            if !folder {return Err("L’adresse WebDAV doit désigner un dossier.".into());}
            result.used = number(r,"quota-used-bytes");
            result.free = number(r,"quota-available-bytes");
            root = true;
            continue;
        }
        let Some(name) = location.strip_prefix(&format!("{base}/")) else {continue};
        if name.is_empty() || name.contains('/') || name.chars().any(char::is_control) { continue; }
        let modified = prop(r,"getlastmodified").and_then(|n|n.text())
            .and_then(|v| DateTime::parse_from_rfc2822(v).ok()).map(|d|d.timestamp_millis());
        result.entries.push(Entry { name:name.to_string(), folder, size:number(r,"getcontentlength"), modified });
    }
    if !root { return Err("Dossier non reconnu. Copiez l’URL WebDAV complète depuis Nextcloud.".into()); }
    result.entries.sort_by_key(|e|std::cmp::Reverse(e.modified));
    Ok(result)
}
fn location(base:&str, children:&[String]) -> Result<Url,String> {
    let mut url=Url::parse(base).map_err(|_|"URL WebDAV invalide.")?;
    if url.scheme()!="https" || url.domain().is_none() || !url.username().is_empty()
        || url.password().is_some() || url.query().is_some() || url.fragment().is_some()
        || url.port_or_known_default()!=Some(443) {
        return Err("Utilisez une URL WebDAV HTTPS sans identifiants ni paramètres, sur le port 443.".into());
    }
    {
        let mut seg = url.path_segments_mut().map_err(|_|"Adresse invalide.")?;
        seg.pop_if_empty();
        for item in children {
            if item.is_empty() || item=="." || item==".." || item.contains('/') || item.contains('\\') {
                return Err("Sous-dossier invalide.".into());
            }
            seg.push(item);
        }
        seg.push("");
    }
    Ok(url)
}
pub fn nextcloud(a:&Account, children:&[String]) -> Result<Folder,String> {
    if a.user.is_empty() || a.key.is_empty() || a.user.contains(':') {return Err("Identifiant et mot de passe d’application requis.".into());}
    let url = location(&a.url,children)?;
    let method=Method::from_bytes(b"PROPFIND").map_err(|_|"Méthode WebDAV invalide.")?;
    let r=client()?.request(method,url.clone()).basic_auth(&a.user,Some(a.key.as_str()))
        .header("Depth","1").header("Content-Type","application/xml; charset=utf-8")
        .body(r#"<?xml version="1.0"?><d:propfind xmlns:d="DAV:"><d:prop><d:resourcetype/><d:getcontentlength/><d:getlastmodified/><d:quota-used-bytes/><d:quota-available-bytes/></d:prop></d:propfind>"#)
        .send().map_err(|_|"Nextcloud inaccessible. Vérifiez l’URL et le certificat HTTPS.")?;
    parse_dav(&body(r,207)?,&url)
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn only_dates_from_hosting() {
        let v=parse_list(r#"{"code":200,"data":[{"domain":"site.example","date_expiration":"2027-02-28","owner":12},{"domain":"site2.example","date_expiration":"2027-02-29"}]}"#).unwrap();
        assert_eq!(v[0].date_expiration.as_deref(),Some("2027-02-28"));
        assert!(v[1].date_expiration.is_none());
        assert!(!serde_json::to_string(&v).unwrap().contains("owner"));
    }
    #[test]
    fn webdav_paths() {
        for url in ["http://example.org", "https://foo@host.tld", "https://example.org?key=test"] {
            assert!(location(url,&[]).is_err());
        }
        assert!(location("https://example.org",&["..".into()]).is_err());
        assert_eq!(location("https://example.org/dav/",&["Mes données".into()]).unwrap().path(),"/dav/Mes%20donn%C3%A9es/");
    }
    #[test]
    fn metadata_only() {
        let xml = r#"<d:multistatus xmlns:d="DAV:">
          <d:response><d:href>/a/</d:href><d:propstat><d:prop><d:resourcetype><d:collection/></d:resourcetype><d:quota-used-bytes>162</d:quota-used-bytes><d:quota-available-bytes>-3</d:quota-available-bytes></d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>
          <d:response><d:href>/a/mon%20copie.zip</d:href><d:propstat><d:prop><d:resourcetype/><d:getcontentlength>42</d:getcontentlength><d:getlastmodified>Mon, 01 Jan 2024 12:00:00 GMT</d:getlastmodified></d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>
        </d:multistatus>"#;
        let a=parse_dav(xml,&Url::parse("https://example.org/a/").unwrap()).unwrap();
        assert_eq!(a.used,Some(162));
        assert_eq!(a.free,None);
        assert_eq!(a.entries[0].name,"mon copie.zip");
        assert_eq!(a.entries[0].size,Some(42));
        assert!(a.entries[0].modified.is_some());
    }
}
