import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { removeBrowserAccounts } from './cleanup';
import { expectFitsViewport, openShop, ShopApi, signIn } from './shop-fixture';

test('check profile history, unit round trips and starter templates', async ({ browser, page, baseURL }) => {
  const owner = 'browser-' + randomUUID() + '@example.test';
  const email = 'browser-' + randomUUID() + '@example.test';
  const password = 'Custom#' + randomUUID();
  const office = await browser.newContext({ isMobile:true, hasTouch:true, viewport: { width: 360, height: 840 } });
  const setup = await browser.newContext();
  const api = new ShopApi(await setup.newPage());
  const studio = await office.newPage();
  page.setDefaultTimeout(120000);
  studio.setDefaultTimeout(120000);
  page.setDefaultNavigationTimeout(150000); studio.setDefaultNavigationTimeout(150000); try {
    const shop = await openShop(api, new URL(baseURL!).origin, owner, password, 'Design studio ' + randomUUID().slice(0, 8));
    api.token = '';
    await api.send('POST', '/api/auth/register-customer', {
      firstName: 'Ada', lastName: 'Obi', phone: '+2348012345678', email, password, confirmPassword: password,
    });
    await page.setViewportSize({ width: 360, height: 840 });
    await signIn(page, shop + '/customer/login', email, password);

    await page.getByRole('button',{name:'Create profile'}).click();
    await page.getByLabel('Profile name').fill('Wedding');
    await page.getByPlaceholder('Leave blank for yourself').fill('Bisi Ade');
    const unit=page.getByLabel('Measurement unit');
    await unit.selectOption('in');
    await page.getByLabel('Measurement name').fill('Chest');
    const length=page.getByRole('textbox',{name:/Length/});
    await expect(length).toHaveValue('');
    await length.fill('36');
    for(const fraction of ['¼','½','¾'])await page.getByRole('button',{name:'Add '+fraction+' in to Chest'}).click();
    await expect(length).toHaveValue('37.5');
    await length.fill('37 1/8');
    for(let i=0;i<3;i++){await unit.selectOption('cm');await capture(page,'unit-cm');await unit.selectOption('in');}
    await expect(length).toHaveValue('37 1/8');
    await capture(page,'wearer');
    await page.getByRole('button',{name:'Save profile'}).click();
    await expect(page.getByRole('button', { name: 'Create profile' })).toBeVisible();
    await page.getByRole('button',{name:'Edit Wedding'}).click();
    await length.fill('38');
    await page.getByRole('button',{name:'Save profile'}).click();
    await page.getByText(/Previous measurements/).click();
    await expect(page.getByText(/Chest.*37.125/)).toBeVisible();
    await capture(page,'history');
    await signIn(studio,shop+'/login',owner,password);
    await studio.getByRole('heading', { name: 'Business dashboard' }).waitFor();
    await capture(studio,'dashboard');
    await studio.goto(shop+'/backoffice/measurements');
    const names=studio.getByLabel('Template name',{exact:true});
    await expect(names).toHaveCount(3);
    await expect(studio.getByLabel('Preferred unit')).toHaveValue('in');
    await names.first().fill('Long shirt');
    await studio.getByLabel('Preferred unit').selectOption('cm');
    studio.once('dialog',d=>d.accept());
    await studio.getByRole('button',{name:'Delete template'}).last().click();
    await studio.getByRole('button',{name:'Save settings'}).click();
    await expect(studio.getByText('Settings saved.')).toBeVisible();
    await studio.reload();
    await expect(names).toHaveCount(2);
    await expect(names.first()).toHaveValue('Long shirt');
    await expect(studio.getByLabel('Preferred unit')).toHaveValue('cm');
    await capture(studio,'settings');
  } finally {
    await Promise.allSettled([office.close(), setup.close()]);
    removeBrowserAccounts(owner, email);
  }
});

test.use({isMobile:true,hasTouch:true,viewport:{width:360,height:820}});
async function capture(p,id){
 const stats=await p.evaluate(()=>[location.pathname,innerWidth,document.documentElement.scrollWidth,document.documentElement.scrollHeight,navigator.maxTouchPoints]);
 console.log(id, ...stats);
 await p.screenshot({path:'artifacts/signoff/'+id+'.jpg',fullPage:true,quality:55});
}
