#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod api;
mod ssh;

use api::{Account, Folder, Hosting, Login};
use tauri::async_runtime::spawn_blocking;
use std::sync::{Arc, Mutex};
use serde::Serialize;

type Slot = Mutex<Option<Arc<Account>>>;
#[derive(Default)]
struct Sessions { lws: Slot, cloud: Slot }
fn account(slot: &Slot, login: Option<Login>) -> Result<Arc<Account>,String> {
    if let Some(input) = login { return Ok(Arc::new(input.into())); }
    slot.lock().map_err(|_|"Session indisponible.")?.clone().ok_or("Reconnectez le service.".into())
}
fn set(slot:&Slot, a:Option<Arc<Account>>) -> Result<(),String> {
    *slot.lock().map_err(|_|"Session indisponible.")?=a;
    Ok(())
}
async fn task<T,F>(f:F) -> Result<T,String>
where T:Send+'static, F:FnOnce()->Result<T,String> + Send + 'static {
    spawn_blocking(f).await.map_err(|_|"La tâche a été interrompue.")?
}

#[tauri::command]
async fn hosting(state:tauri::State<'_,Sessions>, login:Option<Login>) -> Result<Vec<Hosting>,String> {
    let connecting = login.is_some();
    let a = account(&state.lws, login)?;
    let tmp = a.clone();
    let rows = task(move ||api::domains(&tmp)).await?;
    if connecting { set(&state.lws,Some(a))?; }
    Ok(rows)
}
#[tauri::command]
async fn dav(state:tauri::State<'_,Sessions>, login:Option<Login>, path:Vec<String>) -> Result<Folder,String> {
    let connecting = login.is_some();
    let a = account(&state.cloud, login)?;
    let tmp = a.clone();
    let rows=task(move ||api::nextcloud(&tmp,&path)).await?;
    if connecting { set(&state.cloud,Some(a))?; }
    Ok(rows)
}
#[tauri::command]
fn disconnect(state:tauri::State<'_,Sessions>, service:String) -> Result<(),String> {
    match service.as_str() {
        "lws"=>set(&state.lws,None),
        "cloud"=>set(&state.cloud,None),
        _=>Err("Service inconnu.".into())
    }
}
#[tauri::command]
async fn metrics(target:ssh::Target) -> Result<ssh::Metrics,String> {
    task(move ||ssh::read(target)).await
}

#[derive(Serialize)]
struct Export { saved: bool }
#[tauri::command]
async fn export_file(kind:String, data:String) -> Result<Export,String> {
    task(move || {
        let (name,ext) = match kind.as_str() {
            "ical"=>("S-view-Echeances.ics","ics"),
            "inventory"=>("S-view-Abonnements.json","json"),
            _=>return Err("Format inconnu.".into()),
        };
        if data.len()>4*1024*1024 {return Err("Export trop volumineux.".into());}
        let chosen=rfd::FileDialog::new().add_filter(ext,&[ext]).set_file_name(name).save_file();
        if let Some(p)=chosen {
            if p.extension().and_then(|e|e.to_str())!=Some(ext) {
                return Err(format!("Utilisez l’extension .{ext}."));
            }
            std::fs::write(p,data).map_err(|_|"Impossible d’enregistrer le fichier.")?;
            return Ok(Export{saved:true});
        }
        Ok(Export{saved:false})
    }).await
}
fn main() {
    tauri::Builder::default()
        .manage(Sessions::default())
        .invoke_handler(tauri::generate_handler![hosting,dav,disconnect,metrics,export_file])
        .run(tauri::generate_context!())
        .expect("Démarrage impossible");
}
