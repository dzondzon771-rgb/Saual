'use strict';
const $=(selector, root=document)=>root.querySelector(selector);
const $$=(selector, root=document)=>[...root.querySelectorAll(selector)];
const closeMenus=(except=null)=>$$('.menu[open]').forEach(m=>{ if(m!==except) m.open=false; });
document.addEventListener('click',e=>{
    const element=e.target.closest('button,a');
    closeMenus(e.target.closest('.menu'));
    if(e.target.matches('dialog')){
        const b=e.target.getBoundingClientRect();
        if(e.clientX<b.left || e.clientX>b.right || e.clientY<b.top || e.clientY>b.bottom) e.target.close();
    }
    if(!element) return;
    if(element.hasAttribute('data-close')) element.closest('dialog').close();
    if(element.hasAttribute('data-dismiss')) element.closest('.toast').remove();
    if(element.dataset.dialog) { closeMenus(); document.getElementById(element.dataset.dialog).showModal(); }
    if(element.dataset.share) {
        closeMenus();
        $('#shareLink').value=new URL('/s/'+element.dataset.share,location.origin).href;
        $('.shareTitle').textContent=element.dataset.title;
        $('#openLink').href=$('#shareLink').value;
        $('#copyStatus').textContent='';
        $('#localNotice').hidden=!['127.0.0.1','localhost','[::1]'].includes(location.hostname);
        $('#sharing').showModal();
    }
    if(element.hasAttribute('data-delete')){
        e.preventDefault();closeMenus();
        $('#confirm .target').textContent=element.dataset.delete;
        $('#deleteNow').onclick=()=>{ $('#deleteNow').disabled=true; element.form.requestSubmit(element); };
        $('#confirm').showModal();
    }
    if(element.dataset.sort){sortRows(element.dataset.sort);closeMenus();}
});
document.addEventListener('keydown',e=>{if(e.key==='Escape')closeMenus();});
$$('.menu').forEach(d=>d.addEventListener('toggle',()=>{
    if(!d.open)return;
    const menu=$('.pop',d);
    d.classList.remove('above');
    const pos=menu.getBoundingClientRect();
    if(pos.bottom>innerHeight-16 && pos.top>pos.height+50)d.classList.add('above');
}));
if($('.toast:not(.bad)')) setTimeout(()=>$('.toast')?.remove(),4400);
$('#copyLink')?.addEventListener('click',async()=>{
    try {
        await navigator.clipboard.writeText($('#shareLink').value);
        $('#copyStatus').textContent='Сілтеме көшірілді.';
    }catch{
        $('#shareLink').select();
        $('#copyStatus').textContent='Сілтемені көшіру үшін Ctrl+C басыңыз.';
    }
});

if($('#profileForm')){
    function name(value){
        $('.avatar').textContent=value.split(/\s+/).slice(0,2).map(w=>[...w][0]).join('').toLocaleUpperCase('kk');
        $('.profile-name').textContent=value;$('#profileInput').value=value;
    }
    try{name(localStorage.getItem('saualProfile')||'Әкімші');}catch{}
    $('#profileForm').addEventListener('submit',e=>{
        e.preventDefault();const value=$('#profileInput').value.trim()||'Әкімші';
        name(value);try{localStorage.setItem('saualProfile',value);}catch{}
        $('#profile').close();
    });
}

const rows=$$('#surveys tr');
function sortRows(sort){
    const list=rows.slice();
    if(sort==='az')list.sort((a,b)=>a.dataset.title.localeCompare(b.dataset.title,'kk'));
    if(sort==='count')list.sort((a,b)=>b.dataset.count-a.dataset.count);
    if(sort==='old')list.reverse();
    $('#surveys').append(...list);
    $$('[data-sort]').forEach(btn=>btn.classList.toggle('selected',btn.dataset.sort===sort));
}
if($('#search')){
    let state='all';
    const filter=()=>{
        const query=$('#search').value.toLocaleLowerCase('kk').trim();
        for(const row of rows)row.hidden=(state!=='all' && state!==row.dataset.state)||
            !row.dataset.title.toLocaleLowerCase('kk').includes(query);
        $('#empty').hidden=rows.some(r=>!r.hidden);
    };
    $$('[data-filter]').forEach(btn=>btn.addEventListener('click',()=>{
        state=btn.dataset.filter;
        $$('[data-filter]').forEach(b=>{ b.classList.toggle('active',b===btn);b.setAttribute('aria-pressed',String(b===btn)); });
        filter();
    }));
    $('#search').addEventListener('input',filter);
    $('#clear')?.addEventListener('click',()=>{ $('#search').value='';$('[data-filter="all"]').click(); });
    window.addEventListener('pageshow',filter);
}
$('#pickReport')?.addEventListener('change',e=>{ location.href='/report/'+e.target.value; });
$('#period')?.addEventListener('change',e=>e.target.form.requestSubmit());
$('[data-refresh]')?.addEventListener('click',()=>location.reload());
$('#print')?.addEventListener('click',()=>{closeMenus();window.print();});

function validateText(el){
    const blank=el.required && el.value && !el.value.trim();
    el.setCustomValidity(blank?'Бос орынның орнына мәтін жазыңыз.':'');
    if(el.validity.valueMissing)el.setCustomValidity('Бұл өрісті толтырыңыз.');
}
if($('#answer')){
    const form=$('#answer'), questions=$$('.question',form);
    function update(){
        let count=0;
        questions.forEach(q=>{
            const area=$('textarea,input[type="text"]',q),required=q.dataset.required==='true';
            const answered=area ? !!area.value.trim() : !!$('input:checked',q);
            if(answered)count++;
            if(area)validateText(area);
            else $('input',q).setCustomValidity(!answered&&required?'Жауапты таңдаңыз.':'');
        });
        const first=$('input,textarea',questions[0]);
        if(count===0 && questions.every(q=>q.dataset.required==='false'))first.setCustomValidity('Кем дегенде бір сұраққа жауап беріңіз.');
        $('#bar').style.width=(100*count/questions.length)+'%';
        $('#completed').textContent=count+' / '+questions.length;
    }
    $$('[data-reset]').forEach(b=>b.addEventListener('click',()=>{
        $$('input',b.closest('.question')).forEach(c=>c.checked=false);update();
    }));
    form.addEventListener('input',update);update();
    form.addEventListener('submit',()=>{ $('.submit-line button').disabled=true; });
    window.addEventListener('pageshow',e=>{ update(); if(e.persisted) location.reload(); });
}

// Refresh a live report when the response count changes, without interrupting a dialog.
const report=$('.report-head[data-counter]');
if(report){
    let checking=false;
    const busy=()=>document.hidden || $('dialog[open],.menu[open],select:focus') || window.getSelection().toString();
    async function checkReport(){
        if(checking || busy())return;
        checking=true;
        try{
            const response=await fetch(report.dataset.counter,{redirect:'error'});
            if(!response.ok)return;
            const stats=await response.json();
            if(!busy() && (stats.total!==Number(report.dataset.count) ||
                stats.revision!==Number(report.dataset.revision)))location.reload();
        }catch{
            // Keep the current report visible if a request fails.
        }finally{checking=false;}
    }
    setInterval(checkReport,8000);
    document.addEventListener('visibilitychange',checkReport);
}

// Only single-choice questions have mutually exclusive slices.
$$('.chart-switch').forEach(button=>{
    const card=button.closest('.result');
    const parts=$$('.part',card);
    const total=parts.reduce((sum,part)=>sum+Number(part.dataset.votes),0);
    let count=0;
    const stops=parts.map((part,i)=>{
        const color='hsl('+((255+i*137)%360)+' 64% 52%)';
        part.style.setProperty('--slice',color);
        const start=100*count/total;
        count+=Number(part.dataset.votes);
        return color+' '+start+'% '+(100*count/total)+'%';
    });
    const pie=document.createElement('div');
    pie.className='survey-pie no-print';
    pie.style.backgroundImage='conic-gradient('+stops.join(',')+')';
    pie.setAttribute('aria-hidden','true');
    $('.distribution',card).before(pie);
    button.addEventListener('click',()=>{
        button.setAttribute('aria-pressed',String(card.classList.toggle('show-pie')));
    });
});
